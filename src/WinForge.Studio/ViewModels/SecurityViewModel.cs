using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using WinForge.Core.Security;
using WinForge.Studio.Models;
using WinForge.Studio.Services;

namespace WinForge.Studio.ViewModels;

/// <summary>Segurança e sistema: tudo desmarcado; opções que reduzem a proteção ficam destacadas.</summary>
public sealed partial class SecurityViewModel : ObservableObject
{
    private static readonly HashSet<string> NotSettings =
        [nameof(HasAlerts), nameof(IsHomeEdition), nameof(CanUseLatestUpdates), nameof(IsSecurityOnlyOnHome)];

    private readonly ProjectSession _session;
    private bool _loading;

    [ObservableProperty] private bool _disableSmartAppControl;
    [ObservableProperty] private bool _disableSmartScreenWindows;
    [ObservableProperty] private bool _disableSmartScreenEdge;
    [ObservableProperty] private bool _preventDeviceEncryption;
    [ObservableProperty] private ChoiceOption<MemoryIntegrityMode> _memoryIntegrity;
    [ObservableProperty] private bool _disableFastStartup;
    [ObservableProperty] private bool _enableLongPaths;
    [ObservableProperty] private bool _enableRemoteDesktop;
    [ObservableProperty] private bool _setRemoteSignedPolicy;
    [ObservableProperty] private bool _disableWpbt;
    [ObservableProperty] private bool _blockHardwareApps;
    [ObservableProperty] private ChoiceOption<SuggestionsMode> _suggestions;
    [ObservableProperty] private ChoiceOption<PowerPlan> _powerPlan;
    [ObservableProperty] private bool _hideEdgeFirstRun;
    [ObservableProperty] private bool _disableEdgeStartupBoost;
    [ObservableProperty] private bool _disableEdgeBackgroundMode;
    [ObservableProperty] private bool _gamingSystemResponsiveness;
    [ObservableProperty] private bool _gamingCpuPriority;
    [ObservableProperty] private bool _gamingHighScheduling;
    [ObservableProperty] private bool _disableWindowsAi;
    [ObservableProperty] private bool _disableEdgeAi;
    [ObservableProperty] private bool _disableOfficeAi;
    [ObservableProperty] private bool _disableDiagnosticData;
    [ObservableProperty] private bool _disableInkingTypingImprovement;
    [ObservableProperty] private bool _disableTailoredExperiences;
    [ObservableProperty] private bool _disableFeedbackRequests;
    [ObservableProperty] private bool _blockOneDriveBackup;
    [ObservableProperty] private bool _passwordsNeverExpire;
    [ObservableProperty] private bool _showCrashDetails;
    [ObservableProperty] private bool _disableStorageSense;
    [ObservableProperty] private bool _disableTelemetryServices;
    [ObservableProperty] private bool _disableAdvertisingId;
    [ObservableProperty] private bool _disableAppLaunchTracking;
    [ObservableProperty] private bool _disableLanguageListAccess;
    [ObservableProperty] private bool _disableOnlineSpeech;
    [ObservableProperty] private bool _disableSearchHistory;
    [ObservableProperty] private bool _disableSearchHighlights;
    [ObservableProperty] private bool _denyLocation;
    [ObservableProperty] private bool _disableGameDvr;
    [ObservableProperty] private bool _disableEdgeRecommendations;
    [ObservableProperty] private bool _disableEdgeTelemetry;
    [ObservableProperty] private bool _disableEdgeSidebar;
    [ObservableProperty] private bool _disableEdgeDefaultBrowserPrompt;
    [ObservableProperty] private bool _removeAiExtras;
    [ObservableProperty] private ChoiceOption<SysMainMode> _sysMain;
    [ObservableProperty] private ChoiceOption<UacLevel> _uac;
    [ObservableProperty] private bool _skipPrivacyQuestions;
    [ObservableProperty] private bool _disableFindMyDevice;
    [ObservableProperty] private bool _skipSetupUpdates;
    [ObservableProperty] private bool _controllerHomeIgnoresXbox;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanUseLatestUpdates), nameof(IsSecurityOnlyOnHome))]
    private ChoiceOption<UpdatePolicy> _updatePolicy;

    /// <summary>Alertas do fim da página: um tópico por linha.</summary>
    public ObservableCollection<string> Alerts { get; } = [];

    [ObservableProperty] private bool _updatesAsSoonAsAvailable;
    [ObservableProperty] private bool _preventUpdateAutoRestart;
    [ObservableProperty] private ChoiceOption<DeliveryOptimizationMode> _deliveryOptimization;
    [ObservableProperty] private bool _hasAlerts;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSecurityOnlyOnHome))]
    private bool _isHomeEdition;

    /// <summary>"Somente segurança" já adia as atualizações de recursos; não combina com recebê-las primeiro.</summary>
    public bool CanUseLatestUpdates => UpdatePolicy.Value != Core.Security.UpdatePolicy.SecurityOnly;

    public bool IsSecurityOnlyOnHome => IsHomeEdition && UpdatePolicy.Value == Core.Security.UpdatePolicy.SecurityOnly;

    public SecurityViewModel(ProjectSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        _session = session;
        _memoryIntegrity = MemoryIntegrityModes[0];
        _powerPlan = PowerPlanOptions[0];
        _suggestions = SuggestionModes[0];
        _updatePolicy = UpdatePolicies[0];
        _deliveryOptimization = DeliveryModes[0];
        _sysMain = SysMainModes[0];
        _uac = UacLevels[0];
        session.ProjectReplaced += (_, _) => Load();
        session.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ProjectSession.Project))
            {
                IsHomeEdition = _session.Project.Target.Edition?.StartsWith("Core", StringComparison.OrdinalIgnoreCase) == true;
            }
        };
        Load();
    }

    public static IReadOnlyList<ChoiceOption<MemoryIntegrityMode>> MemoryIntegrityModes { get; } =
    [
        new(MemoryIntegrityMode.Preserve, "Não alterar"),
        new(MemoryIntegrityMode.Enable, "Ativar"),
        new(MemoryIntegrityMode.Disable, "Desativar"),
    ];

    public static IReadOnlyList<ChoiceOption<PowerPlan>> PowerPlanOptions { get; } =
        [.. Enum.GetValues<PowerPlan>().Select(static p => new ChoiceOption<PowerPlan>(p, PowerPlans.Label(p)))];

    public static IReadOnlyList<ChoiceOption<SuggestionsMode>> SuggestionModes { get; } =
    [
        new(SuggestionsMode.Preserve, "Não alterar"),
        new(SuggestionsMode.Disable, "Desativar"),
        new(SuggestionsMode.DisableKeepMobileDevices, "Desativar, exceto dispositivos móveis"),
    ];

    public static IReadOnlyList<ChoiceOption<UpdatePolicy>> UpdatePolicies { get; } =
    [
        new(Core.Security.UpdatePolicy.Preserve, "Normal"),
        new(Core.Security.UpdatePolicy.SecurityOnly, "Somente segurança"),
        new(Core.Security.UpdatePolicy.NotifyOnly, "Apenas avisar"),
    ];

    public static IReadOnlyList<ChoiceOption<DeliveryOptimizationMode>> DeliveryModes { get; } =
    [
        new(DeliveryOptimizationMode.Preserve, "Não alterar"),
        new(DeliveryOptimizationMode.LocalNetwork, "Rede local"),
        new(DeliveryOptimizationMode.LocalAndInternet, "Rede local e internet"),
        new(DeliveryOptimizationMode.Disabled, "Desativada"),
    ];

    /// <summary>Os quatro níveis do controle deslizante do Windows; o UAC nunca é desligado.</summary>
    public static IReadOnlyList<ChoiceOption<UacLevel>> UacLevels { get; } =
    [
        new(UacLevel.Preserve, "Não alterar"),
        new(UacLevel.AlwaysNotify, "Sempre notificar"),
        new(UacLevel.Default, "Notificar alterações de apps"),
        new(UacLevel.NoDimming, "Notificar sem escurecer a tela"),
        new(UacLevel.NeverNotify, "Nunca notificar"),
    ];

    public static IReadOnlyList<ChoiceOption<SysMainMode>> SysMainModes { get; } =
        [.. Enum.GetValues<SysMainMode>().Select(static m => new ChoiceOption<SysMainMode>(m, SysMainRules.Label(m)))];

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (!_loading && e.PropertyName is not null && !NotSettings.Contains(e.PropertyName))
        {
            Push();
        }
    }

    private SecuritySettings Build() => new()
    {
        DisableSmartAppControl = DisableSmartAppControl,
        DisableSmartScreenWindows = DisableSmartScreenWindows,
        DisableSmartScreenEdge = DisableSmartScreenEdge,
        PreventDeviceEncryption = PreventDeviceEncryption,
        MemoryIntegrity = MemoryIntegrity.Value,
        PowerPlan = PowerPlan.Value,
        DisableFastStartup = DisableFastStartup,
        EnableLongPaths = EnableLongPaths,
        EnableRemoteDesktop = EnableRemoteDesktop,
        SetRemoteSignedPolicy = SetRemoteSignedPolicy,
        DisableWpbt = DisableWpbt,
        BlockHardwareApps = BlockHardwareApps,
        Suggestions = Suggestions.Value,
        HideEdgeFirstRun = HideEdgeFirstRun,
        DisableEdgeStartupBoost = DisableEdgeStartupBoost,
        DisableEdgeBackgroundMode = DisableEdgeBackgroundMode,
        GamingSystemResponsiveness = GamingSystemResponsiveness,
        GamingCpuPriority = GamingCpuPriority,
        GamingHighScheduling = GamingHighScheduling,
        DisableWindowsAi = DisableWindowsAi,
        DisableEdgeAi = DisableEdgeAi,
        DisableOfficeAi = DisableOfficeAi,
        DisableDiagnosticData = DisableDiagnosticData,
        DisableInkingTypingImprovement = DisableInkingTypingImprovement,
        DisableTailoredExperiences = DisableTailoredExperiences,
        DisableFeedbackRequests = DisableFeedbackRequests,
        BlockOneDriveBackup = BlockOneDriveBackup,
        UpdatePolicy = UpdatePolicy.Value,
        UpdatesAsSoonAsAvailable = UpdatesAsSoonAsAvailable && CanUseLatestUpdates,
        PreventUpdateAutoRestart = PreventUpdateAutoRestart,
        DeliveryOptimization = DeliveryOptimization.Value,
        // Mudou para a etapa 2 (Windows e idioma): mantém o que já está no projeto.
        BypassHardwareRequirements = _session.Project.Security.BypassHardwareRequirements,
        PasswordsNeverExpire = PasswordsNeverExpire,
        ShowCrashDetails = ShowCrashDetails,
        DisableStorageSense = DisableStorageSense,
        DisableTelemetryServices = DisableTelemetryServices,
        DisableAdvertisingId = DisableAdvertisingId,
        DisableAppLaunchTracking = DisableAppLaunchTracking,
        DisableLanguageListAccess = DisableLanguageListAccess,
        DisableOnlineSpeech = DisableOnlineSpeech,
        DisableSearchHistory = DisableSearchHistory,
        DisableSearchHighlights = DisableSearchHighlights,
        DenyLocation = DenyLocation,
        DisableGameDvr = DisableGameDvr,
        DisableEdgeRecommendations = DisableEdgeRecommendations,
        DisableEdgeTelemetry = DisableEdgeTelemetry,
        DisableEdgeSidebar = DisableEdgeSidebar,
        DisableEdgeDefaultBrowserPrompt = DisableEdgeDefaultBrowserPrompt,
        RemoveAiExtras = RemoveAiExtras,
        SysMain = SysMain.Value,
        Uac = Uac.Value,
        SkipPrivacyQuestions = SkipPrivacyQuestions,
        DisableFindMyDevice = DisableFindMyDevice,
        SkipSetupUpdates = SkipSetupUpdates,
        // Automático com backup de drivers (WinForgeProject.EffectiveSecurity); projetos antigos mantêm a escolha.
        BlockDriverUpdates = _session.Project.Security.BlockDriverUpdates,
        RestoreDriverUpdatesAfterSetup = _session.Project.Security.RestoreDriverUpdatesAfterSetup,
        ControllerHomeIgnoresXbox = ControllerHomeIgnoresXbox,
    };

    private void Push()
    {
        var settings = Build();
        _session.Update(p => p with { Security = settings });
        Refresh(settings);
    }

    private void Load()
    {
        _loading = true;
        var s = _session.Project.Security;
        DisableSmartAppControl = s.DisableSmartAppControl;
        DisableSmartScreenWindows = s.DisableSmartScreenWindows;
        DisableSmartScreenEdge = s.DisableSmartScreenEdge;
        PreventDeviceEncryption = s.PreventDeviceEncryption;
        MemoryIntegrity = MemoryIntegrityModes.First(o => o.Value == s.MemoryIntegrity);
        PowerPlan = PowerPlanOptions.First(o => o.Value == s.PowerPlan);
        DisableFastStartup = s.DisableFastStartup;
        EnableLongPaths = s.EnableLongPaths;
        EnableRemoteDesktop = s.EnableRemoteDesktop;
        SetRemoteSignedPolicy = s.SetRemoteSignedPolicy;
        DisableWpbt = s.DisableWpbt;
        BlockHardwareApps = s.BlockHardwareApps;
        Suggestions = SuggestionModes.First(o => o.Value == s.Suggestions);
        HideEdgeFirstRun = s.HideEdgeFirstRun;
        DisableEdgeStartupBoost = s.DisableEdgeStartupBoost;
        DisableEdgeBackgroundMode = s.DisableEdgeBackgroundMode;
        GamingSystemResponsiveness = s.GamingSystemResponsiveness;
        GamingCpuPriority = s.GamingCpuPriority;
        GamingHighScheduling = s.GamingHighScheduling;
        DisableWindowsAi = s.DisableWindowsAi;
        DisableEdgeAi = s.DisableEdgeAi;
        DisableOfficeAi = s.DisableOfficeAi;
        DisableDiagnosticData = s.DisableDiagnosticData;
        DisableInkingTypingImprovement = s.DisableInkingTypingImprovement;
        DisableTailoredExperiences = s.DisableTailoredExperiences;
        DisableFeedbackRequests = s.DisableFeedbackRequests;
        BlockOneDriveBackup = s.BlockOneDriveBackup;
        UpdatePolicy = UpdatePolicies.First(o => o.Value == s.UpdatePolicy);
        UpdatesAsSoonAsAvailable = s.UpdatesAsSoonAsAvailable;
        PreventUpdateAutoRestart = s.PreventUpdateAutoRestart;
        DeliveryOptimization = DeliveryModes.First(o => o.Value == s.DeliveryOptimization);
        PasswordsNeverExpire = s.PasswordsNeverExpire;
        ShowCrashDetails = s.ShowCrashDetails;
        DisableStorageSense = s.DisableStorageSense;
        DisableTelemetryServices = s.DisableTelemetryServices;
        DisableAdvertisingId = s.DisableAdvertisingId;
        DisableAppLaunchTracking = s.DisableAppLaunchTracking;
        DisableLanguageListAccess = s.DisableLanguageListAccess;
        DisableOnlineSpeech = s.DisableOnlineSpeech;
        DisableSearchHistory = s.DisableSearchHistory;
        DisableSearchHighlights = s.DisableSearchHighlights;
        DenyLocation = s.DenyLocation;
        DisableGameDvr = s.DisableGameDvr;
        DisableEdgeRecommendations = s.DisableEdgeRecommendations;
        DisableEdgeTelemetry = s.DisableEdgeTelemetry;
        DisableEdgeSidebar = s.DisableEdgeSidebar;
        DisableEdgeDefaultBrowserPrompt = s.DisableEdgeDefaultBrowserPrompt;
        RemoveAiExtras = s.RemoveAiExtras;
        SysMain = SysMainModes.First(o => o.Value == s.SysMain);
        Uac = UacLevels.First(o => o.Value == s.Uac);
        SkipPrivacyQuestions = s.SkipPrivacyQuestions;
        DisableFindMyDevice = s.DisableFindMyDevice;
        SkipSetupUpdates = s.SkipSetupUpdates;
        ControllerHomeIgnoresXbox = s.ControllerHomeIgnoresXbox;
        IsHomeEdition = _session.Project.Target.Edition?.StartsWith("Core", StringComparison.OrdinalIgnoreCase) == true;
        _loading = false;
        Refresh(s);
    }

    private void Refresh(SecuritySettings s)
    {
        Alerts.Clear();
        foreach (var item in s.WeakeningChoices())
        {
            Alerts.Add(item);
        }

        if (IsHomeEdition && s.EnableRemoteDesktop)
        {
            Alerts.Add("A edição Home não hospeda Área de Trabalho Remota");
        }

        if (IsSecurityOnlyOnHome)
        {
            Alerts.Add("A edição Home ignora o adiamento das atualizações de recursos");
        }

        HasAlerts = Alerts.Count > 0;
    }
}
