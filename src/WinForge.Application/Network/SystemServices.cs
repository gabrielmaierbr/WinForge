using System.Globalization;
using System.Text.RegularExpressions;
using WinForge.Core.Network;
using WinForge.Core.Security;

namespace WinForge.Application.Network;

/// <summary>Resultado de uma alteração no Windows (código Win32 quando falha).</summary>
public sealed record SystemChangeResult(bool Succeeded, int ErrorCode, string Message);

/// <summary>Plano de energia ativo e tempos em minutos (0 = nunca; nulo = não lido).</summary>
public sealed record PowerState(PowerPlan Plan, string? PlanName, int? MonitorAc, int? MonitorDc, int? SleepAc, int? SleepDc, bool HasBattery);

/// <summary>Área de Trabalho Remota: disponível (não é Home) e ativada.</summary>
public sealed record RdpState(bool Available, bool Enabled);

/// <summary>SysMain (Superfetch): existe, está habilitado (início automático ou manual), está rodando; tipos de mídia dos discos.</summary>
public sealed record SysMainState(bool Exists, bool Enabled, bool Running, IReadOnlyList<string> MediaTypes);

/// <summary>
/// Configurações do painel "Sistema" no Setup Center. Nada é alterado ao ler; cada alteração
/// vem de um clique com confirmação. Em demonstração as alterações são simuladas.
/// </summary>
public interface ISystemSettings
{
    Task<PowerState> ReadPowerAsync(CancellationToken cancellationToken);

    Task<SystemChangeResult> SetPowerAsync(PowerPlan plan, int monitorAc, int monitorDc, int sleepAc, int sleepDc, CancellationToken cancellationToken);

    RdpState ReadRdp();

    Task<SystemChangeResult> SetRdpAsync(bool enable, CancellationToken cancellationToken);

    ProxyState ReadProxy();

    /// <summary><paramref name="server"/> nulo desliga o proxy. <paramref name="alsoSystem"/> também ajusta o WinHTTP (serviços).</summary>
    Task<SystemChangeResult> SetProxyAsync(string? server, string? bypass, bool alsoSystem, CancellationToken cancellationToken);

    Task<SysMainState> ReadSysMainAsync(CancellationToken cancellationToken);

    Task<SystemChangeResult> SetSysMainAsync(bool enable, CancellationToken cancellationToken);

    /// <summary>Em domínio, a conta e a senha renomeiam também a conta do computador no AD.</summary>
    Task<SystemChangeResult> RenameComputerAsync(string newName, string? account, string? password, CancellationToken cancellationToken);
}

/// <summary>Saída do <c>sc.exe query</c>: o rótulo ("STATE"/"ESTADO") muda com o idioma; o código e o nome do estado não (4 RUNNING).</summary>
public static partial class ServiceText
{
    public static bool IsRunning(string output) => StateCode().Match(output ?? string.Empty) is { Success: true } m && m.Groups[1].Value == "4";

    [GeneratedRegex(@":\s*(\d+)\s+(?:RUNNING|STOPPED|START_PENDING|STOP_PENDING|CONTINUE_PENDING|PAUSE_PENDING|PAUSED)\b")]
    private static partial Regex StateCode();
}

/// <summary>Leitura da saída do powercfg (texto traduzido: usa só GUIDs e valores 0x).</summary>
public static partial class PowerCfgText
{
    public static string? ActiveScheme(string output)
    {
        var m = SchemeGuid().Match(output ?? string.Empty);
        return m.Success ? m.Value.ToLowerInvariant() : null;
    }

    public static string? ActiveSchemeName(string output)
    {
        var m = SchemeName().Match(output ?? string.Empty);
        return m.Success ? m.Groups[1].Value.Trim() : null;
    }

    /// <summary>"/q" de uma configuração: os dois últimos valores 0x são AC e DC, em segundos → minutos.</summary>
    public static (int? Ac, int? Dc) Timeouts(string output)
    {
        var values = HexValue().Matches(output ?? string.Empty).Select(static m => m.Groups[1].Value).ToList();
        if (values.Count < 2)
        {
            return (null, null);
        }

        static int Minutes(string hex) => (int)(uint.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 60);
        return (Minutes(values[^2]), Minutes(values[^1]));
    }

    [GeneratedRegex(@"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}", RegexOptions.CultureInvariant)]
    private static partial Regex SchemeGuid();

    [GeneratedRegex(@"\(([^)]+)\)\s*\*?\s*$", RegexOptions.CultureInvariant | RegexOptions.Multiline)]
    private static partial Regex SchemeName();

    [GeneratedRegex(@":\s*0x([0-9a-fA-F]{8})\s*$", RegexOptions.CultureInvariant | RegexOptions.Multiline)]
    private static partial Regex HexValue();
}
