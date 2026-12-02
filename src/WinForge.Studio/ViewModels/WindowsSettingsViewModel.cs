using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using WinForge.Core.Catalogs;
using WinForge.Core.Features;
using WinForge.Core.Project;
using WinForge.Core.Validation;
using WinForge.Studio.Services;

namespace WinForge.Studio.ViewModels;

/// <summary>
/// Idioma, teclado, nome do computador e fuso. Valores sensíveis vêm sempre de listas
/// com IDs exatos; o usuário não digita IDs.
/// </summary>
public sealed partial class WindowsSettingsViewModel : ObservableObject
{
    private static readonly HashSet<string> TrackedProperties =
    [
        nameof(LocaleCustom), nameof(UiLanguage), nameof(UserLocale), nameof(SystemLocale),
        nameof(Keyboard1), nameof(Keyboard2), nameof(Keyboard3),
        nameof(ComputerNameMode), nameof(ComputerName), nameof(TimeZoneCustom), nameof(TimeZone),
        nameof(JoinDomainNow), nameof(DomainName), nameof(DomainAccount),
        nameof(WifiMode), nameof(WifiSsid), nameof(WifiAuthentication), nameof(WifiHidden),
    ];

    public static IReadOnlyList<CatalogOption> WifiAuthentications { get; } =
    [
        new(nameof(Core.Project.WifiAuthentication.Wpa2Personal), "WPA2-Personal (AES)"),
        new(nameof(Core.Project.WifiAuthentication.Wpa3Personal), "WPA3-Personal (AES)"),
        new(nameof(Core.Project.WifiAuthentication.Open), "Aberta (sem senha)"),
    ];

    private readonly ProjectSession _session;
    private bool _loading;

    [ObservableProperty]
    private bool _localeCustom;

    [ObservableProperty]
    private CatalogOption? _uiLanguage;

    [ObservableProperty]
    private CatalogOption? _userLocale;

    [ObservableProperty]
    private CatalogOption? _systemLocale;

    [ObservableProperty]
    private CatalogOption? _keyboard1;

    [ObservableProperty]
    private CatalogOption? _keyboard2;

    [ObservableProperty]
    private CatalogOption? _keyboard3;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNameRandom), nameof(IsNameManual))]
    private ComputerNameMode _computerNameMode;

    [ObservableProperty]
    private string _computerName = string.Empty;

    /// <summary>Falso = "Não entrar ou configurar depois" (padrão).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(JoinDomainLater))]
    private bool _joinDomainNow;

    [ObservableProperty]
    private string _domainName = string.Empty;

    [ObservableProperty]
    private string _domainAccount = string.Empty;

    public bool JoinDomainLater
    {
        get => !JoinDomainNow;
        set => JoinDomainNow = !value;
    }

    /// <summary>Senha só em memória (sessão); nunca gravada no projeto.</summary>
    public string DomainPassword
    {
        get => _session.DomainJoinPassword;
        set
        {
            _session.DomainJoinPassword = value ?? string.Empty;
            OnPropertyChanged();
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsWifiDefault), nameof(IsWifiSkip), nameof(IsWifiConfigure))]
    private WifiMode _wifiMode;

    [ObservableProperty]
    private string _wifiSsid = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WifiNeedsPassword))]
    private CatalogOption _wifiAuthentication = WifiAuthentications[0];

    [ObservableProperty]
    private bool _wifiHidden;

    public bool IsWifiDefault
    {
        get => WifiMode == WifiMode.Default;
        set
        {
            if (value)
            {
                WifiMode = WifiMode.Default;
            }
        }
    }

    public bool IsWifiSkip
    {
        get => WifiMode == WifiMode.Skip;
        set
        {
            if (value)
            {
                WifiMode = WifiMode.Skip;
            }
        }
    }

    public bool IsWifiConfigure
    {
        get => WifiMode == WifiMode.Configure;
        set
        {
            if (value)
            {
                WifiMode = WifiMode.Configure;
            }
        }
    }

    public bool WifiNeedsPassword => WifiAuthentication.Id != nameof(Core.Project.WifiAuthentication.Open);

    /// <summary>Senha do Wi-Fi só em memória (sessão); nunca gravada no projeto.</summary>
    public string WifiPassword
    {
        get => _session.WifiPassword;
        set
        {
            _session.WifiPassword = value ?? string.Empty;
            OnPropertyChanged();
            RefreshIssues();
        }
    }

    [ObservableProperty]
    private bool _timeZoneCustom;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsTimeZoneUnset))]
    private CatalogOption? _timeZone;

    /// <summary>Mostra "Não definido" na caixa do fuso.</summary>
    public bool IsTimeZoneUnset => TimeZone is null;

    [ObservableProperty]
    private bool _hasIssues;

    public WindowsSettingsViewModel(ProjectSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        _session = session;
        TimeZones = new ObservableCollection<CatalogOption>(TimeZoneCatalog.GetWindowsTimeZones());
        OptionalKeyboards = new ObservableCollection<CatalogOption>([NoKeyboard, .. KeyboardLayoutCatalog.All]);
        session.ProjectReplaced += (_, _) => Load();
        session.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ProjectSession.SelectedEdition))
            {
                RefreshUiLanguages();
            }
        };

        // A página é criada sob demanda: aplica o filtro da edição já escolhida.
        _loading = true;
        RefreshUiLanguages();
        _loading = false;
        Load();
    }

    public static CatalogOption NoKeyboard { get; } = new(string.Empty, "(nenhum)");

    public ObservableCollection<CatalogOption> Languages { get; } = new(LanguageCatalog.All);

    /// <summary>Idiomas de exibição: só os presentes na edição escolhida da ISO, quando houver.</summary>
    public ObservableCollection<CatalogOption> UiLanguages { get; } = new(LanguageCatalog.All);

    [ObservableProperty]
    private string _uiLanguageHint = "Escolha a ISO para ver só os idiomas presentes na imagem.";

    public ObservableCollection<CatalogOption> Keyboards { get; } = new(KeyboardLayoutCatalog.All);

    public ObservableCollection<CatalogOption> OptionalKeyboards { get; }

    public ObservableCollection<CatalogOption> TimeZones { get; }

    public ObservableCollection<ValidationIssue> Issues { get; } = [];

    public bool IsNameRandom
    {
        get => ComputerNameMode == ComputerNameMode.Random;
        set
        {
            if (value)
            {
                ComputerNameMode = ComputerNameMode.Random;
            }
        }
    }

    public bool IsNameManual
    {
        get => ComputerNameMode == ComputerNameMode.Manual;
        set
        {
            if (value)
            {
                ComputerNameMode = ComputerNameMode.Manual;
            }
        }
    }

    partial void OnLocaleCustomChanged(bool value)
    {
        if (value && !_loading && UiLanguage is null)
        {
            _loading = true;
            UiLanguage = Find(UiLanguages, "pt-BR") ?? UiLanguages.FirstOrDefault();
            UserLocale = UiLanguage is null ? null : Find(Languages, UiLanguage.Id);
            SystemLocale = UserLocale;
            Keyboard1 = Find(Keyboards, "0416:00010416");
            Keyboard2 = NoKeyboard;
            Keyboard3 = NoKeyboard;
            _loading = false;
        }
    }

    partial void OnTimeZoneCustomChanged(bool value)
    {
        if (value && !_loading && TimeZone is null)
        {
            _loading = true;
            TimeZone = TimeZones.FirstOrDefault(static z => z.Id == TimeZoneInfo.Local.Id) ?? TimeZones.FirstOrDefault();
            _loading = false;
        }
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (!_loading && e.PropertyName is not null && TrackedProperties.Contains(e.PropertyName))
        {
            Push();
        }
    }

    private void Push()
    {
        string[] keyboards =
        [
            .. new[] { Keyboard1, Keyboard2, Keyboard3 }
                .Where(static k => k is not null && k.Id.Length > 0)
                .Select(static k => k!.Id),
        ];

        var locale = LocaleCustom
            ? new LocaleSettings(ChoiceMode.Custom, UiLanguage?.Id, keyboards, SystemLocale?.Id, UserLocale?.Id)
            : LocaleSettings.Preserve;
        var name = new ComputerNameSettings(ComputerNameMode, ComputerNameMode == ComputerNameMode.Manual ? ComputerName.Trim() : null);
        var timeZone = TimeZoneCustom ? new TimeZoneSettings(ChoiceMode.Custom, TimeZone?.Id) : TimeZoneSettings.Preserve;

        var join = JoinDomainNow
            ? new DomainJoinSettings(DomainJoinMode.Now, DomainName.Trim(), DomainAccount.Trim())
            : DomainJoinSettings.Later;

        var wifi = WifiMode == WifiMode.Configure
            ? new WifiSettings(WifiMode.Configure, WifiSsid.Trim(), Enum.Parse<WifiAuthentication>(WifiAuthentication.Id), WifiHidden)
            : new WifiSettings(WifiMode);

        _session.Update(p => p with { Locale = locale, ComputerName = name, TimeZone = timeZone, DomainJoin = join, Wifi = wifi });
        RefreshIssues();
    }

    private void Load()
    {
        _loading = true;
        var project = _session.Project;

        LocaleCustom = project.Locale.Mode == ChoiceMode.Custom;
        UiLanguage = FindOrAdd(UiLanguages, project.Locale.UiLanguage);
        UserLocale = FindOrAdd(Languages, project.Locale.UserLocale);
        SystemLocale = FindOrAdd(Languages, project.Locale.SystemLocale);
        var inputs = project.Locale.InputLocales;
        Keyboard1 = FindOrAdd(Keyboards, inputs.ElementAtOrDefault(0));
        Keyboard2 = FindOrAdd(OptionalKeyboards, inputs.ElementAtOrDefault(1)) ?? NoKeyboard;
        Keyboard3 = FindOrAdd(OptionalKeyboards, inputs.ElementAtOrDefault(2)) ?? NoKeyboard;

        // "Não definir" saiu da tela: o Windows já gera um nome aleatório (projetos antigos passam a Aleatório).
        ComputerNameMode = project.ComputerName.Mode == ComputerNameMode.Preserve ? ComputerNameMode.Random : project.ComputerName.Mode;
        ComputerName = project.ComputerName.Name ?? string.Empty;

        TimeZoneCustom = project.TimeZone.Mode == ChoiceMode.Custom;
        TimeZone = FindOrAdd(TimeZones, project.TimeZone.Id);

        JoinDomainNow = project.DomainJoin.JoinsDuringSetup;
        DomainName = project.DomainJoin.Domain ?? string.Empty;
        DomainAccount = project.DomainJoin.Account ?? string.Empty;
        OnPropertyChanged(nameof(DomainPassword));

        WifiMode = project.Wifi.Mode;
        WifiSsid = project.Wifi.Ssid ?? string.Empty;
        WifiAuthentication = WifiAuthentications.First(a => a.Id == project.Wifi.Authentication.ToString());
        WifiHidden = project.Wifi.Hidden;
        OnPropertyChanged(nameof(WifiPassword));

        _loading = false;
        RefreshIssues();
    }

    private void RefreshIssues()
    {
        Issues.Clear();
        if (LocaleCustom && UiLanguage is null && _session.SelectedEdition is not null)
        {
            Issues.Add(new ValidationIssue("locale.notInImage", "locale",
                "O idioma escolhido não existe na edição selecionada da ISO. Escolha um idioma da lista.", ValidationSeverity.Error));
        }

        foreach (var issue in ProjectValidator.Validate(_session.Project).Issues
                     .Where(static i => i.Field.StartsWith("locale", StringComparison.Ordinal)
                                        || i.Field.StartsWith("computer", StringComparison.Ordinal)
                                        || i.Field.StartsWith("wifi", StringComparison.Ordinal)))
        {
            Issues.Add(issue);
        }

        if (_session.Project.Wifi.NeedsPassword && WifiSettings.CheckPassword(WifiPassword) is { } wifiPassword)
        {
            Issues.Add(new ValidationIssue("wifi.password", "wifi", wifiPassword, ValidationSeverity.Error));
        }

        HasIssues = Issues.Count > 0;
    }

    private void RefreshUiLanguages()
    {
        var edition = _session.SelectedEdition;
        var wasLoading = _loading;
        _loading = true;
        var current = UiLanguage?.Id;
        UiLanguages.Clear();
        if (edition is null || edition.Languages.Count == 0)
        {
            foreach (var option in LanguageCatalog.All)
            {
                UiLanguages.Add(option);
            }

            UiLanguageHint = "Escolha a ISO para ver só os idiomas presentes na imagem.";
        }
        else
        {
            foreach (var id in edition.Languages)
            {
                UiLanguages.Add(Find(LanguageCatalog.All, id) ?? new CatalogOption(id, id));
            }

            UiLanguageHint = $"Idiomas presentes em {edition.Label}: {string.Join(", ", edition.Languages)}.";
        }

        UiLanguage = current is null ? null : Find(UiLanguages, current);
        _loading = wasLoading;
        if (!_loading)
        {
            Push();
        }
    }

    private static CatalogOption? Find(IEnumerable<CatalogOption> options, string id) =>
        options.FirstOrDefault(o => string.Equals(o.Id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>Valor vindo de projeto existente fora do catálogo aparece marcado, sem ser descartado.</summary>
    private static CatalogOption? FindOrAdd(ObservableCollection<CatalogOption> options, string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        var found = Find(options, id);
        if (found is not null)
        {
            return found;
        }

        var imported = new CatalogOption(id, $"{id} (valor do projeto, fora da lista)");
        options.Add(imported);
        return imported;
    }
}
