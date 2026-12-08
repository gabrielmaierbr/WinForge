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
        [nameof(WeakeningSummary), nameof(HasWeakening), nameof(IsHomeEdition), nameof(CanUseLatestUpdates), nameof(IsSecurityOnlyOnHome)];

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
    [ObservableProperty] private bool _bypassHardwareRequirements;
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
    [ObservableProperty] private bool _blockDriverUpdates;
    [ObservableProperty] private bool _restoreDriverUpdatesAfterSetup;
    [ObservableProperty] private bool _controllerHomeIgnoresXbox;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanUseLatestUpdates), nameof(IsSecurityOnlyOnHome))]
    private ChoiceOption<UpdatePolicy> _updatePolicy;

    [ObservableProperty] private bool _updatesAsSoonAsAvailable;
    [ObservableProperty] private bool _preventUpdateAutoRestart;
    [ObservableProperty] private ChoiceOption<DeliveryOptimizationMode> _deliveryOptimization;
    [ObservableProperty] private string _weakeningSummary = string.Empty;
    [ObservableProperty] private bool _hasWeakening;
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
        new(MemoryIntegrityMode.Preserve, "Não alterar (padrão do Windows)"),
        new(MemoryIntegrityMode.Enable, "Ativar"),
        new(MemoryIntegrityMode.Disable, "Desativar"),
    ];

    public static IReadOnlyList<ChoiceOption<PowerPlan>> PowerPlanOptions { get; } =
        [.. Enum.GetValues<PowerPlan>().Select(static p => new ChoiceOption<PowerPlan>(p, PowerPlans.Label(p)))];

    public static IReadOnlyList<ChoiceOption<SuggestionsMode>> SuggestionModes { get; } =
    [
        new(SuggestionsMode.Preserve, "Não alterar"),
        new(SuggestionsMode.Disable, "Desativar sugestões e instalação silenciosa de apps"),
        new(SuggestionsMode.DisableKeepMobileDevices, "Desativar, mantendo \"Gerenciar dispositivos móveis\""),
    ];

    public static IReadOnlyList<ChoiceOption<UpdatePolicy>> UpdatePolicies { get; } =
    [
        new(Core.Security.UpdatePolicy.Preserve, "Normal (padrão do Windows)"),
        new(Core.Security.UpdatePolicy.SecurityOnly, "Somente atualizações de segurança"),
        new(Core.Security.UpdatePolicy.NotifyOnly, "Apenas avisar (baixar e instalar quando você escolher)"),
    ];

    public static IReadOnlyList<ChoiceOption<DeliveryOptimizationMode>> DeliveryModes { get; } =
    [
        new(DeliveryOptimizationMode.Preserve, "Não alterar (padrão do Windows)"),
        new(DeliveryOptimizationMode.LocalNetwork, "Somente PCs da rede local"),
        new(DeliveryOptimizationMode.LocalAndInternet, "PCs da rede local e da internet"),
        new(DeliveryOptimizationMode.Disabled, "Desativada (baixar só da Microsoft)"),
    ];

    /// <summary>Os quatro níveis do controle deslizante do Windows; o UAC nunca é desligado.</summary>
    public static IReadOnlyList<ChoiceOption<UacLevel>> UacLevels { get; } =
    [
        new(UacLevel.Preserve, "Não alterar (padrão do Windows)"),
        new(UacLevel.AlwaysNotify, "Sempre notificar"),
        new(UacLevel.Default, "Notificar só quando apps tentarem fazer alterações"),
        new(UacLevel.NoDimming, "Notificar sem escurecer a área de trabalho"),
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
        BypassHardwareRequirements = BypassHardwareRequirements,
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
        BlockDriverUpdates = BlockDriverUpdates,
        RestoreDriverUpdatesAfterSetup = BlockDriverUpdates && RestoreDriverUpdatesAfterSetup,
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
        BypassHardwareRequirements = s.BypassHardwareRequirements;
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
        BlockDriverUpdates = s.BlockDriverUpdates;
        RestoreDriverUpdatesAfterSetup = s.RestoreDriverUpdatesAfterSetup;
        ControllerHomeIgnoresXbox = s.ControllerHomeIgnoresXbox;
        IsHomeEdition = _session.Project.Target.Edition?.StartsWith("Core", StringComparison.OrdinalIgnoreCase) == true;
        _loading = false;
        Refresh(s);
    }

    private void Refresh(SecuritySettings s)
    {
        var weakening = s.WeakeningChoices();
        HasWeakening = weakening.Count > 0;
        WeakeningSummary = string.Join("; ", weakening) + ". Você vai confirmar essas escolhas antes de gerar a ISO.";
    }
}
