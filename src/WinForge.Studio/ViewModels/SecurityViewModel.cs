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
        [nameof(WeakeningSummary), nameof(HasWeakening), nameof(IsHomeEdition)];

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
    [ObservableProperty] private string _weakeningSummary = string.Empty;
    [ObservableProperty] private bool _hasWeakening;
    [ObservableProperty] private bool _isHomeEdition;

    public SecurityViewModel(ProjectSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        _session = session;
        _memoryIntegrity = MemoryIntegrityModes[0];
        _powerPlan = PowerPlanOptions[0];
        _suggestions = SuggestionModes[0];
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
