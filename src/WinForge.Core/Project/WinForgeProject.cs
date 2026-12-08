using WinForge.Core.Accounts;
using WinForge.Core.Applications;
using WinForge.Core.Debloat;
using WinForge.Core.Drivers;
using WinForge.Core.Personalization;
using WinForge.Core.Security;

namespace WinForge.Core.Project;

/// <summary>
/// Projeto do Studio (<c>project.winforge.json</c>). Nunca contém segredos (docs/06).
/// Todas as opções começam em Preserve.
/// </summary>
public sealed record WinForgeProject
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    public Guid ProjectId { get; init; } = Guid.NewGuid();

    public string Name { get; init; } = "Novo projeto";

    public WindowsTarget Target { get; init; } = WindowsTarget.Unknown;

    public SourceIsoSettings SourceIso { get; init; } = SourceIsoSettings.None;

    public LocaleSettings Locale { get; init; } = LocaleSettings.Preserve;

    public ComputerNameSettings ComputerName { get; init; } = ComputerNameSettings.Random;

    /// <summary>Ingressar no domínio durante a instalação. Padrão: não (configurar depois).</summary>
    public DomainJoinSettings DomainJoin { get; init; } = DomainJoinSettings.Later;

    public TimeZoneSettings TimeZone { get; init; } = TimeZoneSettings.Preserve;

    /// <summary>Wi-Fi na instalação. Padrão: não altera (o Windows oferece a escolha da rede).</summary>
    public WifiSettings Wifi { get; init; } = WifiSettings.Default;

    public AccountsSettings Accounts { get; init; } = AccountsSettings.Default;

    public DebloatSettings Debloat { get; init; } = DebloatSettings.None;

    public PersonalizationSettings Personalization { get; init; } = PersonalizationSettings.None;

    /// <summary>Informações OEM no Windows instalado (Sobre › Suporte). Padrão: não altera.</summary>
    public SupportInfoSettings Support { get; init; } = SupportInfoSettings.None;

    public SecuritySettings Security { get; init; } = SecuritySettings.None;

    public ApplicationsSettings Applications { get; init; } = ApplicationsSettings.None;

    /// <summary>Backup de drivers levado na ISO (opcional; restauração só se o usuário marcar no Setup Center).</summary>
    public DriversSettings Drivers { get; init; } = DriversSettings.None;

    /// <summary>A ISO leva o Setup Center quando há aplicativos na fila ou um backup de drivers.</summary>
    public bool NeedsSetupCenter => Applications.Queue.Any() || Drivers.IncludesBackup;

    /// <summary>
    /// Segurança aplicada na instalação. Com backup de drivers na ISO, o Windows Update fica sem baixar drivers
    /// automaticamente até o Setup Center terminar os drivers (ou o usuário dispensá-los), para não trocar os do backup.
    /// </summary>
    public SecuritySettings EffectiveSecurity() => Drivers.IncludesBackup
        ? Security with
        {
            BlockDriverUpdates = true,
            RestoreDriverUpdatesAfterSetup = !Security.BlockDriverUpdates || Security.RestoreDriverUpdatesAfterSetup,
        }
        : Security;
}
