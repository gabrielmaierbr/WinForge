using System.Text.RegularExpressions;
using WinForge.Core.Accounts;
using WinForge.Core.Applications;
using WinForge.Core.Debloat;
using WinForge.Core.Features;
using WinForge.Core.Validation;

namespace WinForge.Core.Project;

/// <summary>Validação cruzada do projeto antes de compilar ou exportar.</summary>
public static partial class ProjectValidator
{
    public static ValidationReport Validate(WinForgeProject project)
    {
        ArgumentNullException.ThrowIfNull(project);
        var issues = new List<ValidationIssue>();

        if (project.SchemaVersion != WinForgeProject.CurrentSchemaVersion)
        {
            issues.Add(Error("project.schemaVersion", "project",
                $"Versão de esquema {project.SchemaVersion} não suportada (esperada {WinForgeProject.CurrentSchemaVersion})."));
        }

        ValidateLocale(project.Locale, issues);
        ValidateComputerName(project.ComputerName, issues);
        ValidateDomainJoin(project, issues);
        ValidateTimeZone(project.TimeZone, issues);
        ValidateWifi(project.Wifi, issues);
        issues.AddRange(AccountsValidator.Validate(project.Accounts).Issues);
        ValidateDebloat(project.Debloat, issues);
        ValidateSourceIso(project.SourceIso, issues);
        ValidateSecurity(project, issues);
        issues.AddRange(ApplicationsValidator.Validate(project.Applications));
        ValidateWallpaper(project.Personalization.DesktopWallpaper, "personalization.desktopWallpaper", "área de trabalho", issues);
        ValidateWallpaper(project.Personalization.LockScreenWallpaper, "personalization.lockScreenWallpaper", "tela de bloqueio", issues);
        ValidateColors(project.Personalization, issues);

        return new ValidationReport(issues);
    }

    private static void ValidateDomainJoin(WinForgeProject project, List<ValidationIssue> issues)
    {
        var join = project.DomainJoin;
        if (!join.JoinsDuringSetup)
        {
            return;
        }

        if (Network.DomainInput.ValidateDomain(join.Domain) is { } domainError)
        {
            issues.Add(Error("domain.name", "domain", domainError));
        }

        if (Network.DomainInput.ValidateAccount(join.Account) is { } accountError)
        {
            issues.Add(Error("domain.account", "domain", accountError));
        }

        if (project.Target.Edition is { } edition && edition.StartsWith("Core", StringComparison.OrdinalIgnoreCase))
        {
            issues.Add(Error("domain.home", "domain", "A edição Home não ingressa em domínio. Escolha a edição Pro ou superior em ISO de origem."));
        }
    }

    private static void ValidateWifi(WifiSettings wifi, List<ValidationIssue> issues)
    {
        if (wifi.Mode != WifiMode.Configure)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(wifi.Ssid))
        {
            issues.Add(Error("wifi.ssid.empty", "wifi", "Informe o nome da rede Wi-Fi (SSID)."));
        }
        else if (WifiSettings.SsidBytes(wifi.Ssid) > WifiSettings.MaxSsidBytes || wifi.Ssid.Any(char.IsControl))
        {
            issues.Add(Error("wifi.ssid.invalid", "wifi", $"O nome da rede pode ter no máximo {WifiSettings.MaxSsidBytes} caracteres."));
        }
    }

    private static void ValidateColors(Personalization.PersonalizationSettings p, List<ValidationIssue> issues)
    {
        if (p.AccentColor is not null && Personalization.HexColor.Normalize(p.AccentColor) is null)
        {
            issues.Add(Error("personalization.accent.invalid", "personalization.accentColor", "Cor de destaque inválida. Use o formato #RRGGBB."));
        }

        if (p.WallpaperColor is not null && Personalization.HexColor.Normalize(p.WallpaperColor) is null)
        {
            issues.Add(Error("personalization.wallpaperColor.invalid", "personalization.wallpaperColor", "Cor do papel de parede inválida. Use o formato #RRGGBB."));
        }

        if (p.WallpaperColor is not null && p.DesktopWallpaper is not null)
        {
            issues.Add(Error("personalization.wallpaper.both", "personalization.wallpaperColor", "Escolha imagem ou cor sólida para a área de trabalho, não as duas."));
        }
    }

    private static void ValidateWallpaper(string? path, string field, string label, List<ValidationIssue> issues)
    {
        if (Personalization.WallpaperFiles.IsUrl(path))
        {
            if (Personalization.WallpaperFiles.ValidateUrl(path) is { } urlError)
            {
                issues.Add(Error("personalization.wallpaper.url", field, $"{urlError} ({label})"));
            }

            return;
        }

        if (path is not null && !Personalization.WallpaperFiles.IsSupported(path))
        {
            issues.Add(Error("personalization.wallpaper.format", field,
                $"Imagem da {label} precisa ser JPG, PNG ou BMP."));
        }
    }

    private static void ValidateLocale(LocaleSettings locale, List<ValidationIssue> issues)
    {
        const string field = "locale";
        if (locale.Mode == ChoiceMode.Preserve)
        {
            return;
        }

        if (locale.Mode != ChoiceMode.Custom)
        {
            issues.Add(Error("locale.mode.invalid", field, "Idioma aceita apenas Preservar ou Personalizado."));
            return;
        }

        foreach (var (name, value) in new[]
        {
            ("UiLanguage", locale.UiLanguage),
            ("SystemLocale", locale.SystemLocale),
            ("UserLocale", locale.UserLocale),
        })
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                issues.Add(Error("locale.value.empty", $"{field}.{name}", $"Informe {name}."));
            }
            else if (!LanguageTag().IsMatch(value))
            {
                issues.Add(Error("locale.value.invalid", $"{field}.{name}", $"'{value}' não é um código de idioma válido (ex.: pt-BR)."));
            }
        }

        if (locale.InputLocales.Count == 0)
        {
            issues.Add(Error("locale.keyboard.empty", $"{field}.InputLocales", "Informe pelo menos um layout de teclado."));
        }
        else if (locale.InputLocales.Count > LocaleSettings.MaxInputLocales)
        {
            issues.Add(Error("locale.keyboard.tooMany", $"{field}.InputLocales",
                $"No máximo {LocaleSettings.MaxInputLocales} layouts de teclado."));
        }

        foreach (var input in locale.InputLocales)
        {
            if (!InputLocale().IsMatch(input) && !LanguageTag().IsMatch(input))
            {
                issues.Add(Error("locale.keyboard.invalid", $"{field}.InputLocales",
                    $"'{input}' não é um layout válido (ex.: 0416:00010416 ou pt-BR)."));
            }
        }

        if (locale.InputLocales.Distinct(StringComparer.OrdinalIgnoreCase).Count() != locale.InputLocales.Count)
        {
            issues.Add(Error("locale.keyboard.duplicate", $"{field}.InputLocales", "Layout de teclado repetido."));
        }
    }

    /// <summary>Problemas de um nome de computador (vazio = válido). Usado também no Setup Center.</summary>
    public static IReadOnlyList<string> CheckComputerName(string? name)
    {
        var issues = new List<ValidationIssue>();
        ValidateComputerName(new ComputerNameSettings(ComputerNameMode.Manual, name?.Trim()), issues);
        return [.. issues.Select(static i => i.Message)];
    }

    private static void ValidateComputerName(ComputerNameSettings settings, List<ValidationIssue> issues)
    {
        const string field = "computer.name";
        if (settings.Mode != ComputerNameMode.Manual)
        {
            return;
        }

        var name = settings.Name;
        if (string.IsNullOrWhiteSpace(name))
        {
            issues.Add(Error("computer.name.empty", field, "Informe o nome do computador."));
            return;
        }

        if (name.Length > ComputerNameSettings.MaxLength)
        {
            issues.Add(Error("computer.name.tooLong", field,
                $"Use no máximo {ComputerNameSettings.MaxLength} caracteres (compatibilidade NetBIOS)."));
        }

        if (!ComputerNameChars().IsMatch(name))
        {
            issues.Add(Error("computer.name.invalidChars", field, "Use apenas letras sem acento, números e hífen."));
        }
        else if (name.StartsWith('-') || name.EndsWith('-'))
        {
            issues.Add(Error("computer.name.hyphenEdge", field, "O nome não pode começar nem terminar com hífen."));
        }

        if (name.All(char.IsAsciiDigit))
        {
            issues.Add(Error("computer.name.numeric", field, "O nome não pode ter só números."));
        }
    }

    private static void ValidateTimeZone(TimeZoneSettings settings, List<ValidationIssue> issues)
    {
        const string field = "computer.timeZone";
        if (settings.Mode == ChoiceMode.Preserve)
        {
            return;
        }

        if (settings.Mode != ChoiceMode.Custom)
        {
            issues.Add(Error("computer.timeZone.mode.invalid", field, "Fuso aceita apenas Preservar ou Personalizado."));
            return;
        }

        if (string.IsNullOrWhiteSpace(settings.Id))
        {
            issues.Add(Error("computer.timeZone.empty", field, "Escolha um fuso horário."));
        }
        else if (!TimeZoneInfo.TryConvertWindowsIdToIanaId(settings.Id, out _))
        {
            issues.Add(Error("computer.timeZone.unknown", field,
                $"'{settings.Id}' não é um ID de fuso do Windows (ex.: E. South America Standard Time)."));
        }
    }

    private static void ValidateDebloat(DebloatSettings settings, List<ValidationIssue> issues)
    {
        foreach (var id in settings.SelectedIds.Distinct(StringComparer.Ordinal))
        {
            if (!DebloatCatalog.TryGet(id, out _))
            {
                issues.Add(Error("debloat.unknownItem", "debloat", $"Item de debloat desconhecido: '{id}'."));
            }
        }
    }

    private static void ValidateSecurity(WinForgeProject project, List<ValidationIssue> issues)
    {
        var security = project.Security;
        var edition = project.Target.Edition;
        if (security.EnableRemoteDesktop && edition is not null && edition.StartsWith("Core", StringComparison.OrdinalIgnoreCase))
        {
            issues.Add(Error("system.rdp.homeUnsupported", "system.rdp",
                "A edição Home não hospeda Área de Trabalho Remota. Escolha outra edição ou desmarque o RDP."));
        }

        var weakening = security.WeakeningChoices();
        if (weakening.Count > 0)
        {
            issues.Add(new ValidationIssue("security.weakened", "security",
                "Opções que reduzem a proteção: " + string.Join("; ", weakening) + ".", ValidationSeverity.Warning,
                "Confirme que são necessárias antes de gerar a ISO."));
        }
    }

    private static void ValidateSourceIso(SourceIsoSettings settings, List<ValidationIssue> issues)
    {
        if (settings.ImageIndex is < 1)
        {
            issues.Add(Error("windows.edition.invalidIndex", "windows.edition", "Índice de edição inválido."));
        }
    }

    private static ValidationIssue Error(string code, string field, string message) =>
        new(code, field, message, ValidationSeverity.Error);

    [GeneratedRegex(@"^[a-z]{2,3}(-[A-Za-z0-9]{2,8})*$", RegexOptions.CultureInvariant)]
    private static partial Regex LanguageTag();

    [GeneratedRegex(@"^[0-9A-Fa-f]{4}:[0-9A-Fa-f]{8}$", RegexOptions.CultureInvariant)]
    private static partial Regex InputLocale();

    [GeneratedRegex(@"^[A-Za-z0-9-]+$", RegexOptions.CultureInvariant)]
    private static partial Regex ComputerNameChars();
}
