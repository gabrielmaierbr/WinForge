using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Win32;
using WinForge.Application.Network;
using WinForge.Application.UserData;
using WinForge.Core.Network;
using WinForge.Core.UserData;
using WinForge.Windows.Processes;

namespace WinForge.Windows.Network;

public interface INetworkDrives
{
    IReadOnlyList<NetworkDriveInfo> Read();

    /// <summary>Senha opcional usada só nesta conexão; nunca gravada pelo WinForge.</summary>
    Task<SystemChangeResult> MapAsync(string letter, string path, bool reconnect, string? user, string? password, CancellationToken cancellationToken);

    Task<SystemChangeResult> RemoveAsync(string letter, CancellationToken cancellationToken);
}

public sealed record PrinterState(IReadOnlyList<PrinterInfo> Printers, IReadOnlyList<string> Drivers);

public interface IPrinters
{
    Task<PrinterState> ReadAsync(CancellationToken cancellationToken);

    Task<SystemChangeResult> AddIpAsync(string name, string address, string driver, CancellationToken cancellationToken);

    Task<SystemChangeResult> AddSharedAsync(string connection, CancellationToken cancellationToken);

    Task<SystemChangeResult> SetDefaultAsync(string name, CancellationToken cancellationToken);

    Task<SystemChangeResult> PrintTestPageAsync(string name, CancellationToken cancellationToken);

    Task<SystemChangeResult> RemoveAsync(string name, CancellationToken cancellationToken);
}

/// <summary>
/// Unidades de rede pela API do Windows (WNetAddConnection2). "Reconectar" grava em HKCU\Network
/// do usuário conectado; a senha, quando informada, vale só para esta conexão.
/// </summary>
public sealed partial class WindowsNetworkDrives : INetworkDrives
{
    private const int ResourceTypeDisk = 1;
    private const int ConnectUpdateProfile = 1;

    public IReadOnlyList<NetworkDriveInfo> Read()
    {
        var list = new List<NetworkDriveInfo>();
        using var network = Registry.CurrentUser.OpenSubKey("Network");
        foreach (var letter in network?.GetSubKeyNames() ?? [])
        {
            using var key = network!.OpenSubKey(letter);
            if (key?.GetValue("RemotePath") is string path)
            {
                list.Add(new NetworkDriveInfo(letter.ToUpperInvariant() + ":", path));
            }
        }

        foreach (var drive in DriveInfo.GetDrives().Where(static d => d.DriveType == DriveType.Network))
        {
            var letter = drive.Name[..2];
            if (!list.Any(d => d.Letter == letter))
            {
                list.Add(new NetworkDriveInfo(letter, Connection(letter) ?? "?"));
            }
        }

        return [.. list.OrderBy(static d => d.Letter, StringComparer.Ordinal)];
    }

    public Task<SystemChangeResult> MapAsync(string letter, string path, bool reconnect, string? user, string? password, CancellationToken cancellationToken) =>
        Task.Run(() =>
        {
            var local = letter.TrimEnd(':').ToUpperInvariant() + ":";
            var resource = new NetResource { Type = ResourceTypeDisk, LocalName = local, RemoteName = path };
            var code = WNetAddConnection2(ref resource, string.IsNullOrEmpty(password) ? null : password,
                string.IsNullOrWhiteSpace(user) ? null : user, reconnect ? ConnectUpdateProfile : 0);
            return code == 0
                ? new SystemChangeResult(true, 0, $"{local} conectado a {path}.")
                : new SystemChangeResult(false, code, Describe(code));
        }, cancellationToken);

    public Task<SystemChangeResult> RemoveAsync(string letter, CancellationToken cancellationToken) =>
        Task.Run(() =>
        {
            var local = letter.TrimEnd(':').ToUpperInvariant() + ":";
            var code = WNetCancelConnection2(local, ConnectUpdateProfile, true);
            // Sem conexão ativa (2250), remove só o registro de reconexão.
            if (code == 2250)
            {
                using var network = Registry.CurrentUser.OpenSubKey("Network", writable: true);
                network?.DeleteSubKeyTree(local.TrimEnd(':'), throwOnMissingSubKey: false);
                code = 0;
            }

            return code == 0 ? new SystemChangeResult(true, 0, $"{local} removido.") : new SystemChangeResult(false, code, Describe(code));
        }, cancellationToken);

    private static string? Connection(string letter)
    {
        var buffer = new char[512];
        var size = buffer.Length;
        return WNetGetConnection(letter, buffer, ref size) == 0 ? new string(buffer, 0, Array.IndexOf(buffer, '\0') is var i and >= 0 ? i : size) : null;
    }

    private static string Describe(int code) => code switch
    {
        53 or 67 => "Compartilhamento não encontrado. Confira o caminho e a rede.",
        5 or 86 or 1326 => "Acesso negado: usuário ou senha incorretos, ou sem permissão no compartilhamento.",
        85 => "A letra já está em uso.",
        1219 => "Já existe uma conexão com esse servidor usando outro usuário.",
        _ => new System.ComponentModel.Win32Exception(code).Message + $" (código {code})",
    };

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NetResource
    {
        public int Scope;
        public int Type;
        public int DisplayType;
        public int Usage;
        public string? LocalName;
        public string? RemoteName;
        public string? Comment;
        public string? Provider;
    }

#pragma warning disable SYSLIB1054 // NetResource tem strings: DllImport clássico é mais simples aqui.
    [DllImport("mpr.dll", CharSet = CharSet.Unicode)]
    private static extern int WNetAddConnection2(ref NetResource resource, string? password, string? user, int flags);

    [DllImport("mpr.dll", CharSet = CharSet.Unicode)]
    private static extern int WNetCancelConnection2(string name, int flags, bool force);

    [DllImport("mpr.dll", CharSet = CharSet.Unicode)]
    private static extern int WNetGetConnection(string localName, [Out] char[] remoteName, ref int length);
#pragma warning restore SYSLIB1054
}

/// <summary>
/// Impressoras com os cmdlets do Windows (scripts fixos; nomes e endereços já validados vão por variáveis de ambiente).
/// Só usa drivers já instalados: nenhum download nem injeção de driver.
/// </summary>
public sealed class PowerShellPrinters : IPrinters, IPrinterRestorer
{
    private static string PowerShellPath => Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");

    public async Task<PrinterState> ReadAsync(CancellationToken cancellationToken)
    {
        var r = await Run(ReadScript, null, cancellationToken).ConfigureAwait(false);
        if (r.ExitCode != 0 || r.StandardOutput.Trim().Length == 0)
        {
            throw new InvalidOperationException("Não foi possível ler as impressoras: " + r.StandardError.Trim());
        }

        using var doc = JsonDocument.Parse(r.StandardOutput);
        var printers = doc.RootElement.GetProperty("printers").EnumerateArray()
            .Select(static p => new PrinterInfo(p.GetProperty("name").GetString() ?? "?", p.GetProperty("driver").GetString() ?? string.Empty,
                p.GetProperty("port").GetString() ?? string.Empty, p.GetProperty("default").GetBoolean(), p.GetProperty("connection").GetBoolean()))
            .OrderBy(static p => p.Name, StringComparer.OrdinalIgnoreCase).ToList();
        var drivers = doc.RootElement.GetProperty("drivers").EnumerateArray().Select(static d => d.GetString()).OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToList();
        return new PrinterState(printers, drivers);
    }

    /// <summary>Impressoras com a porta (endereço) e o .inf do driver, para o backup. Só lê.</summary>
    public static async Task<IReadOnlyList<PrinterFound>> ReadForBackupAsync(CancellationToken cancellationToken)
    {
        var r = await Run(BackupScript, null, cancellationToken).ConfigureAwait(false);
        if (r.ExitCode != 0 || r.StandardOutput.Trim().Length == 0)
        {
            throw new InvalidOperationException("Não foi possível ler as impressoras: " + r.StandardError.Trim());
        }

        return ParseBackupList(r.StandardOutput);
    }

    public static IReadOnlyList<PrinterFound> ParseBackupList(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement.ValueKind == JsonValueKind.Array ? doc.RootElement.EnumerateArray().ToList() : [doc.RootElement];
        return [.. root.Where(static p => p.ValueKind == JsonValueKind.Object).Select(static p => new PrinterFound(
            Text(p, "name") ?? string.Empty, Text(p, "driver") ?? string.Empty, Text(p, "port") ?? string.Empty, Text(p, "host"),
            p.TryGetProperty("connection", out var c) && c.ValueKind == JsonValueKind.True,
            p.TryGetProperty("default", out var d) && d.ValueKind == JsonValueKind.True,
            Text(p, "inf")))];

        static string? Text(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 } t ? t : null;
    }

    public async Task<IReadOnlyList<string>> PrinterNamesAsync(CancellationToken cancellationToken) =>
        [.. (await ReadAsync(cancellationToken).ConfigureAwait(false)).Printers.Select(static p => p.Name)];

    public Task<SystemChangeResult> AddDriverAsync(string driver, string? infPath, CancellationToken cancellationToken) =>
        Change(AddDriverScript, new() { ["WF_DRIVER"] = driver, ["WF_INF"] = infPath ?? string.Empty }, $"Driver {driver} instalado.", cancellationToken);

    public Task<SystemChangeResult> AddIpAsync(string name, string address, string driver, CancellationToken cancellationToken) =>
        Change(AddIpScript, new() { ["WF_NAME"] = name, ["WF_IP"] = address, ["WF_DRIVER"] = driver }, $"Impressora {name} adicionada.", cancellationToken);

    public Task<SystemChangeResult> AddSharedAsync(string connection, CancellationToken cancellationToken) =>
        Change("Add-Printer -ConnectionName $env:WF_CONN", new() { ["WF_CONN"] = connection }, $"Impressora {connection} conectada.", cancellationToken);

    public Task<SystemChangeResult> SetDefaultAsync(string name, CancellationToken cancellationToken) =>
        Change(DefaultScript, new() { ["WF_NAME"] = name }, $"{name} agora é a impressora padrão.", cancellationToken);

    public Task<SystemChangeResult> PrintTestPageAsync(string name, CancellationToken cancellationToken) =>
        Change("$p = Get-CimInstance Win32_Printer | Where-Object { $_.Name -eq $env:WF_NAME }; if (-not $p) { throw 'Impressora não encontrada.' }; $r = Invoke-CimMethod -InputObject $p -MethodName PrintTestPage; if ($r.ReturnValue -ne 0) { throw ('Falha ' + $r.ReturnValue) }",
            new() { ["WF_NAME"] = name }, $"Página de teste enviada para {name}.", cancellationToken);

    public Task<SystemChangeResult> RemoveAsync(string name, CancellationToken cancellationToken) =>
        Change("Remove-Printer -Name $env:WF_NAME", new() { ["WF_NAME"] = name }, $"Impressora {name} removida.", cancellationToken);

    private static async Task<SystemChangeResult> Change(string script, Dictionary<string, string> env, string ok, CancellationToken ct)
    {
        var r = await Run(script, env, ct).ConfigureAwait(false);
        if (r.ExitCode == 0)
        {
            return new SystemChangeResult(true, 0, ok);
        }

        var error = r.StandardError.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? "erro desconhecido";
        return new SystemChangeResult(false, r.ExitCode, error);
    }

    private static Task<ProcessResult> Run(string script, Dictionary<string, string>? env, CancellationToken ct) =>
        ProcessRunner.RunAsync(PowerShellPath,
            ["-NoLogo", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-Command",
                "$ErrorActionPreference = 'Stop'; [Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false); " + script],
            env, TimeSpan.FromSeconds(90), ct);

    private const string ReadScript = """
        $default = (Get-CimInstance Win32_Printer | Where-Object { $_.Default } | Select-Object -First 1).Name
        $printers = @(Get-Printer | ForEach-Object {
          [ordered]@{ name = "$($_.Name)"; driver = "$($_.DriverName)"; port = "$($_.PortName)"; default = ($_.Name -eq $default); connection = ("$($_.Type)" -eq 'Connection') } })
        $drivers = @(Get-PrinterDriver | ForEach-Object { "$($_.Name)" })
        [ordered]@{ printers = $printers; drivers = $drivers } | ConvertTo-Json -Depth 4 -Compress
        """;

    private const string BackupScript = """
        $default = (Get-CimInstance Win32_Printer | Where-Object { $_.Default } | Select-Object -First 1).Name
        $infs = @{}
        Get-PrinterDriver | ForEach-Object { if ($_.InfPath) { $infs["$($_.Name)"] = "$($_.InfPath)" } }
        $hosts = @{}
        Get-PrinterPort | ForEach-Object { if ($_.PrinterHostAddress) { $hosts["$($_.Name)"] = "$($_.PrinterHostAddress)" } }
        $list = @(Get-Printer | ForEach-Object {
          [ordered]@{ name = "$($_.Name)"; driver = "$($_.DriverName)"; port = "$($_.PortName)"; host = $hosts["$($_.PortName)"];
                      connection = ("$($_.Type)" -eq 'Connection'); default = ($_.Name -eq $default); inf = $infs["$($_.DriverName)"] } })
        ConvertTo-Json -InputObject $list -Depth 3 -Compress
        """;

    /// <summary>pnputil põe o pacote no Driver Store (259 = já estava; 3010 = pede reinício); depois o driver é registrado pelo nome.</summary>
    private const string AddDriverScript = """
        if ($env:WF_INF) {
          & (Join-Path $env:SystemRoot 'System32\pnputil.exe') /add-driver $env:WF_INF | Out-Null
          if ($LASTEXITCODE -ne 0 -and $LASTEXITCODE -ne 259 -and $LASTEXITCODE -ne 3010) { throw ('O pnputil recusou o driver (código ' + $LASTEXITCODE + ').') }
        }
        if (-not (Get-PrinterDriver -Name $env:WF_DRIVER -ErrorAction SilentlyContinue)) { Add-PrinterDriver -Name $env:WF_DRIVER }
        """;

    private const string AddIpScript = """
        $port = 'IP_' + $env:WF_IP
        if (-not (Get-PrinterPort -Name $port -ErrorAction SilentlyContinue)) { Add-PrinterPort -Name $port -PrinterHostAddress $env:WF_IP }
        Add-Printer -Name $env:WF_NAME -DriverName $env:WF_DRIVER -PortName $port
        """;

    /// <summary>Desliga "o Windows gerencia a impressora padrão" para a escolha não ser trocada sozinha.</summary>
    private const string DefaultScript = """
        Set-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows NT\CurrentVersion\Windows' -Name LegacyDefaultPrinterMode -Value 1 -Type DWord
        $p = Get-CimInstance Win32_Printer | Where-Object { $_.Name -eq $env:WF_NAME }
        if (-not $p) { throw 'Impressora não encontrada.' }
        $r = Invoke-CimMethod -InputObject $p -MethodName SetDefaultPrinter
        if ($r.ReturnValue -ne 0) { throw ('Falha ' + $r.ReturnValue) }
        """;
}

/// <summary>Preferência de criptografia automática do dispositivo (PreventDeviceEncryption). Não mexe em volumes.</summary>
public static class AutomaticEncryption
{
    private const string Key = @"SYSTEM\CurrentControlSet\Control\BitLocker";

    public static SystemChangeResult Set(bool prevent)
    {
        using (var policy = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Policies\Microsoft\FVE"))
        {
            if (policy is not null)
            {
                return new SystemChangeResult(false, 0, "Há uma política da organização para o BitLocker: a preferência não é alterada pelo WinForge.");
            }
        }

        using var key = Registry.LocalMachine.CreateSubKey(Key, writable: true);
        if (prevent)
        {
            key.SetValue("PreventDeviceEncryption", 1, RegistryValueKind.DWord);
        }
        else
        {
            key.DeleteValue("PreventDeviceEncryption", throwOnMissingValue: false);
        }

        return new SystemChangeResult(true, 0, prevent ? "Criptografia automática impedida." : "Criptografia automática volta ao padrão do Windows.");
    }
}
