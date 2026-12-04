using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using WinForge.Application.Network;
using WinForge.Core.Network;
using WinForge.Core.Security;
using WinForge.Windows.Processes;

namespace WinForge.Windows.Network;

/// <summary>
/// Energia (powercfg), Área de Trabalho Remota (registro + regras de firewall pelo grupo neutro),
/// proxy (registro do usuário + WinHTTP) e troca de nome (API do Windows). Tudo via ArgumentList ou API,
/// sem shell; valores já validados no Core. Credenciais só em memória.
/// </summary>
public sealed partial class WindowsSystemSettings : ISystemSettings
{
    private const string TerminalServer = @"SYSTEM\CurrentControlSet\Control\Terminal Server";
    private const string RdpTcp = @"SYSTEM\CurrentControlSet\Control\Terminal Server\WinStations\RDP-Tcp";
    private const string InternetSettings = @"Software\Microsoft\Windows\CurrentVersion\Internet Settings";
    private const string RdpFirewallGroup = "@FirewallAPI.dll,-28752";

    private static string PowerCfg => Path.Combine(Environment.SystemDirectory, "powercfg.exe");

    private static string Netsh => Path.Combine(Environment.SystemDirectory, "netsh.exe");

    private static string Sc => Path.Combine(Environment.SystemDirectory, "sc.exe");

    private static string PowerShell => Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");

    public async Task<PowerState> ReadPowerAsync(CancellationToken cancellationToken)
    {
        var active = await Run(PowerCfg, ["/getactivescheme"], cancellationToken).ConfigureAwait(false);
        var video = await Run(PowerCfg, ["/q", "SCHEME_CURRENT", "SUB_VIDEO", "VIDEOIDLE"], cancellationToken).ConfigureAwait(false);
        var sleep = await Run(PowerCfg, ["/q", "SCHEME_CURRENT", "SUB_SLEEP", "STANDBYIDLE"], cancellationToken).ConfigureAwait(false);
        var (monitorAc, monitorDc) = PowerCfgText.Timeouts(video.StandardOutput);
        var (sleepAc, sleepDc) = PowerCfgText.Timeouts(sleep.StandardOutput);
        return new PowerState(PowerPlans.FromSchemeId(PowerCfgText.ActiveScheme(active.StandardOutput)),
            PowerCfgText.ActiveSchemeName(active.StandardOutput), monitorAc, monitorDc, sleepAc, sleepDc, HasBattery());
    }

    public async Task<SystemChangeResult> SetPowerAsync(PowerPlan plan, int monitorAc, int monitorDc, int sleepAc, int sleepDc, CancellationToken cancellationToken)
    {
        if (PowerPlans.SchemeId(plan) is { } scheme)
        {
            var set = await Run(PowerCfg, ["/setactive", scheme], cancellationToken).ConfigureAwait(false);
            if (set.ExitCode != 0)
            {
                // Plano oculto (ex.: Modern Standby): recria com o mesmo GUID e ativa.
                await Run(PowerCfg, ["-duplicatescheme", scheme, scheme], cancellationToken).ConfigureAwait(false);
                set = await Run(PowerCfg, ["/setactive", scheme], cancellationToken).ConfigureAwait(false);
                if (set.ExitCode != 0)
                {
                    return new SystemChangeResult(false, set.ExitCode, "Este plano de energia não está disponível neste computador.");
                }
            }
        }

        foreach (var (setting, minutes) in new[] { ("monitor-timeout-ac", monitorAc), ("monitor-timeout-dc", monitorDc), ("standby-timeout-ac", sleepAc), ("standby-timeout-dc", sleepDc) })
        {
            var r = await Run(PowerCfg, ["/change", setting, minutes.ToString(CultureInfo.InvariantCulture)], cancellationToken).ConfigureAwait(false);
            if (r.ExitCode != 0)
            {
                return new SystemChangeResult(false, r.ExitCode, "Não foi possível alterar os tempos de energia.");
            }
        }

        return new SystemChangeResult(true, 0, "Energia configurada.");
    }

    public RdpState ReadRdp()
    {
        using var ts = Registry.LocalMachine.OpenSubKey(TerminalServer);
        var deny = ts?.GetValue("fDenyTSConnections") is int d ? d : 1;
        return new RdpState(!IsHomeEdition(), deny == 0);
    }

    public async Task<SystemChangeResult> SetRdpAsync(bool enable, CancellationToken cancellationToken)
    {
        if (IsHomeEdition())
        {
            return new SystemChangeResult(false, 50, "O Windows Home não aceita conexões de Área de Trabalho Remota.");
        }

        using (var ts = Registry.LocalMachine.OpenSubKey(TerminalServer, writable: true))
        {
            ts?.SetValue("fDenyTSConnections", enable ? 0 : 1, RegistryValueKind.DWord);
        }

        if (enable)
        {
            // Sempre com autenticação em nível de rede (NLA).
            using var tcp = Registry.LocalMachine.OpenSubKey(RdpTcp, writable: true);
            tcp?.SetValue("UserAuthentication", 1, RegistryValueKind.DWord);
        }

        var fw = await Run(Netsh, ["advfirewall", "firewall", "set", "rule", $"group={RdpFirewallGroup}", "new", $"enable={(enable ? "Yes" : "No")}"], cancellationToken).ConfigureAwait(false);
        return fw.ExitCode == 0
            ? new SystemChangeResult(true, 0, enable ? "Área de Trabalho Remota ativada (com NLA) e liberada no firewall." : "Área de Trabalho Remota desativada.")
            : new SystemChangeResult(false, fw.ExitCode, "A Área de Trabalho Remota foi alterada, mas as regras do firewall não.");
    }

    public async Task<SysMainState> ReadSysMainAsync(CancellationToken cancellationToken)
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\SysMain");
        if (key is null)
        {
            return new SysMainState(false, false, false, []);
        }

        var enabled = key.GetValue("Start") is int start && start is 2 or 3;
        var query = await Run(Sc, ["query", "SysMain"], cancellationToken).ConfigureAwait(false);
        var running = ServiceText.IsRunning(query.StandardOutput);
        var disks = await Run(PowerShell, ["-NoProfile", "-NonInteractive", "-Command", "(Get-PhysicalDisk).MediaType -join ','"], cancellationToken).ConfigureAwait(false);
        var media = disks.StandardOutput.Trim().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return new SysMainState(true, enabled, running, media);
    }

    public async Task<SystemChangeResult> SetSysMainAsync(bool enable, CancellationToken cancellationToken)
    {
        if (!enable)
        {
            await Run(Sc, ["stop", "SysMain"], cancellationToken).ConfigureAwait(false);
        }

        var config = await Run(Sc, ["config", "SysMain", "start=", enable ? "auto" : "disabled"], cancellationToken).ConfigureAwait(false);
        if (config.ExitCode != 0)
        {
            return new SystemChangeResult(false, config.ExitCode, "Não foi possível alterar o serviço SysMain.");
        }

        if (enable)
        {
            await Run(Sc, ["start", "SysMain"], cancellationToken).ConfigureAwait(false);
        }

        return new SystemChangeResult(true, 0, enable ? "SysMain ligado." : "SysMain desligado.");
    }

    public ProxyState ReadProxy()
    {
        using var key = Registry.CurrentUser.OpenSubKey(InternetSettings);
        var enabled = key?.GetValue("ProxyEnable") is int e && e != 0;
        return new ProxyState(enabled, key?.GetValue("ProxyServer") as string, key?.GetValue("ProxyOverride") as string);
    }

    public async Task<SystemChangeResult> SetProxyAsync(string? server, string? bypass, bool alsoSystem, CancellationToken cancellationToken)
    {
        using (var key = Registry.CurrentUser.CreateSubKey(InternetSettings, writable: true))
        {
            key.SetValue("ProxyEnable", server is null ? 0 : 1, RegistryValueKind.DWord);
            if (server is not null)
            {
                key.SetValue("ProxyServer", server, RegistryValueKind.String);
                key.SetValue("ProxyOverride", bypass ?? string.Empty, RegistryValueKind.String);
            }
        }

        // Avisa os programas que as configurações de internet mudaram.
        InternetSetOption(IntPtr.Zero, 39, IntPtr.Zero, 0);
        InternetSetOption(IntPtr.Zero, 37, IntPtr.Zero, 0);

        if (alsoSystem)
        {
            string[] args = server is null
                ? ["winhttp", "reset", "proxy"]
                : string.IsNullOrEmpty(bypass)
                    ? ["winhttp", "set", "proxy", $"proxy-server={server}"]
                    : ["winhttp", "set", "proxy", $"proxy-server={server}", $"bypass-list={bypass}"];
            var r = await Run(Netsh, args, cancellationToken).ConfigureAwait(false);
            if (r.ExitCode != 0)
            {
                return new SystemChangeResult(false, r.ExitCode, "O proxy do usuário foi alterado, mas o do sistema (WinHTTP) não.");
            }
        }

        return new SystemChangeResult(true, 0, server is null ? "Proxy desligado." : $"Proxy definido: {server}.");
    }

    public Task<SystemChangeResult> RenameComputerAsync(string newName, string? account, string? password, CancellationToken cancellationToken) =>
        Task.Run(() =>
        {
            int code;
            if (account is not null)
            {
                code = NetRenameMachineInDomain(null, newName, account, password, 0x2);
            }
            else
            {
                code = SetComputerNameEx(5, newName) ? 0 : Marshal.GetLastPInvokeError();
            }

            return code == 0
                ? new SystemChangeResult(true, 0, $"Nome alterado para {newName.ToUpperInvariant()}. Reinicie para concluir.")
                : new SystemChangeResult(false, code, NetJoinDomainJoiner.Describe(code));
        }, cancellationToken);

    private static bool IsHomeEdition()
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
        return key?.GetValue("EditionID") is string edition && edition.StartsWith("Core", StringComparison.OrdinalIgnoreCase);
    }

    private static bool HasBattery() => GetSystemPowerStatus(out var status) && (status.BatteryFlag & 128) == 0 && status.BatteryFlag != 255;

    private static Task<ProcessResult> Run(string file, string[] args, CancellationToken ct) =>
        ProcessRunner.RunAsync(file, args, null, TimeSpan.FromSeconds(30), ct);

    [StructLayout(LayoutKind.Sequential)]
    private struct SystemPowerStatus
    {
        public byte AcLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public int BatteryLifeTime;
        public int BatteryFullLifeTime;
    }

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetSystemPowerStatus(out SystemPowerStatus status);

    [LibraryImport("kernel32.dll", EntryPoint = "SetComputerNameExW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetComputerNameEx(int nameType, string name);

    [LibraryImport("netapi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int NetRenameMachineInDomain(string? server, string newName, string? account, string? password, uint options);

    [LibraryImport("wininet.dll", EntryPoint = "InternetSetOptionW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool InternetSetOption(IntPtr handle, int option, IntPtr buffer, int length);
}
