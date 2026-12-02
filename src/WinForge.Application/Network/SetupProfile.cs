using System.Text;
using System.Text.Json;
using WinForge.Application.Deployment;
using WinForge.Core.Network;
using WinForge.Core.Security;

namespace WinForge.Application.Network;

public sealed record ProfileProxy(string Host, int Port, string? Exceptions, bool BypassLocal, bool AlsoSystem);

public sealed record ProfilePower(PowerPlan Plan, int MonitorAc, int MonitorDc, int SleepAc, int SleepDc);

public sealed record ProfilePrinter(string Name, string Address, string Driver);

public sealed record ProfileDrive(string Letter, string Path, bool Reconnect);

/// <summary>
/// Perfil de configuração do Setup Center (docs/05): valores comuns a vários computadores, sem segredos
/// e sem identidade única (nome do computador, IP fixo e senhas ficam de fora). Importar só preenche
/// os campos; nada é aplicado sem clique.
/// </summary>
public sealed record SetupProfile(
    int SchemaVersion,
    string? Name,
    IReadOnlyList<string>? DnsServers,
    string? Domain,
    ProfileProxy? Proxy,
    ProfilePower? Power,
    IReadOnlyList<ProfilePrinter>? Printers,
    IReadOnlyList<ProfileDrive>? Drives)
{
    public const int CurrentSchemaVersion = 1;

    public const string Extension = ".wfprofile.json";
}

public static class SetupProfileJson
{
    public static async Task SaveAsync(SetupProfile profile, string path, CancellationToken cancellationToken) =>
        await File.WriteAllTextAsync(path, DeploymentJson.Serialize(Sanitize(profile, out _)), new UTF8Encoding(false), cancellationToken).ConfigureAwait(false);

    /// <summary>Lê e valida o perfil. Itens inválidos são descartados e listados em <paramref name="ignored"/>.</summary>
    public static async Task<(SetupProfile Profile, IReadOnlyList<string> Ignored)> LoadAsync(string path, CancellationToken cancellationToken)
    {
        var text = await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
        var profile = JsonSerializer.Deserialize<SetupProfile>(text, DeploymentJson.Options)
            ?? throw new InvalidDataException("Perfil vazio.");
        if (profile.SchemaVersion != SetupProfile.CurrentSchemaVersion)
        {
            throw new InvalidDataException($"Perfil com versão {profile.SchemaVersion} não suportada.");
        }

        var clean = Sanitize(profile, out var ignored);
        return (clean, ignored);
    }

    /// <summary>Mantém só valores válidos (mesmas regras das telas).</summary>
    public static SetupProfile Sanitize(SetupProfile profile, out IReadOnlyList<string> ignored)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var dropped = new List<string>();

        var dns = profile.DnsServers?.Where(Ipv4Text.IsValidAddress).Take(2).ToList();
        if (profile.DnsServers is not null && dns!.Count != Math.Min(2, profile.DnsServers.Count))
        {
            dropped.Add("DNS inválido");
        }

        var domain = profile.Domain is { } d && DomainInput.ValidateDomain(d) is null ? d.Trim() : null;
        if (profile.Domain is not null && domain is null)
        {
            dropped.Add($"domínio \"{profile.Domain}\"");
        }

        var proxy = profile.Proxy is { } p && ProxyInput.Validate(p.Host, p.Port.ToString(System.Globalization.CultureInfo.InvariantCulture), out _).Count == 0 ? p : null;
        if (profile.Proxy is not null && proxy is null)
        {
            dropped.Add("proxy inválido");
        }

        var power = profile.Power is { } w && w.Plan != PowerPlan.Preserve
            && new[] { w.MonitorAc, w.MonitorDc, w.SleepAc, w.SleepDc }.All(static m => m is >= 0 and <= 999) ? w : null;
        if (profile.Power is not null && power is null)
        {
            dropped.Add("energia inválida");
        }

        var printers = new List<ProfilePrinter>();
        foreach (var printer in profile.Printers ?? [])
        {
            if (ShareInput.ValidatePrinterName(printer.Name) is null && ShareInput.ValidatePrinterAddress(printer.Address) is null && !string.IsNullOrWhiteSpace(printer.Driver))
            {
                printers.Add(printer with { Name = printer.Name.Trim(), Address = printer.Address.Trim() });
            }
            else
            {
                dropped.Add($"impressora \"{printer.Name}\"");
            }
        }

        var drives = new List<ProfileDrive>();
        foreach (var drive in profile.Drives ?? [])
        {
            if (ShareInput.ValidateLetter(drive.Letter, []) is null && ShareInput.ValidateUnc(drive.Path, "rede") is null)
            {
                drives.Add(drive with { Letter = drive.Letter.Trim().TrimEnd(':').ToUpperInvariant() + ":", Path = drive.Path.Trim() });
            }
            else
            {
                dropped.Add($"unidade \"{drive.Letter}\"");
            }
        }

        ignored = dropped;
        return new SetupProfile(SetupProfile.CurrentSchemaVersion, profile.Name?.Trim(), dns is { Count: > 0 } ? dns : null, domain, proxy, power,
            printers, drives);
    }
}
