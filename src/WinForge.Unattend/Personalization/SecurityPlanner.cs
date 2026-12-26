using WinForge.Core.Security;
using WinForge.Unattend.Features;
using static WinForge.Unattend.Personalization.RegistryHive;
using static WinForge.Unattend.Personalization.RegistryValueKind;

namespace WinForge.Unattend.Personalization;

/// <summary>
/// Converte escolhas de segurança/sistema em valores de registro exatos e passos fixos.
/// Nada é gerado para opções desmarcadas. Mecanismos a validar por build no notebook.
/// </summary>
public static class SecurityPlanner
{
    private const string Cdm = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
    private const string EdgePolicy = @"SOFTWARE\Policies\Microsoft\Edge";
    private const string EdgeRecommended = @"SOFTWARE\Policies\Microsoft\Edge\Recommended";
    private const string Wtds = @"SOFTWARE\Microsoft\Windows\CurrentVersion\WTDS\Components";

    public static (IReadOnlyList<RegistryEdit> Edits, IReadOnlyList<ScriptStep> Steps) Plan(SecuritySettings s)
    {
        ArgumentNullException.ThrowIfNull(s);
        var edits = new List<RegistryEdit>();
        var steps = new List<ScriptStep>();

        void Add(string id, RegistryHive hive, string key, string name, RegistryValueKind kind, string value) =>
            edits.Add(new RegistryEdit(id, hive, key, name, kind, value));

        if (s.DisableSmartAppControl)
        {
            Add("security.smartAppControl", Machine, @"SYSTEM\CurrentControlSet\Control\CI\Policy", "VerifiedAndReputablePolicyState", DWord, "0");
        }

        if (s.DisableSmartScreenWindows)
        {
            // Mesmos valores do unattend-generator de C. Schneegans.
            Add("security.smartScreenWindows", Machine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer", "SmartScreenEnabled", Text, "Off");
            foreach (var name in new[] { "ServiceEnabled", "NotifyMalicious", "NotifyPasswordReuse", "NotifyUnsafeApp" })
            {
                Add("security.smartScreenWindows", Machine, Wtds, name, DWord, "0");
            }

            Add("security.smartScreenWindows", Machine, @"SOFTWARE\Policies\Microsoft\Windows Defender Security Center\Systray", "HideSystray", DWord, "1");
            Add("security.smartScreenWindows", DefaultUser, @"Software\Microsoft\Windows\CurrentVersion\AppHost", "EnableWebContentEvaluation", DWord, "0");
            Add("security.smartScreenWindows", DefaultUser, @"Software\Microsoft\Windows\CurrentVersion\AppHost", "PreventOverride", DWord, "0");
        }

        if (s.DisableSmartScreenEdge)
        {
            // Valor padrão (sem nome) das chaves, como no unattend-generator.
            Add("security.smartScreenEdge", DefaultUser, @"Software\Microsoft\Edge\SmartScreenEnabled", string.Empty, DWord, "0");
            Add("security.smartScreenEdge", DefaultUser, @"Software\Microsoft\Edge\SmartScreenPuaEnabled", string.Empty, DWord, "0");
        }

        if (s.PreventDeviceEncryption)
        {
            Add("security.deviceEncryption", Machine, @"SYSTEM\CurrentControlSet\Control\BitLocker", "PreventDeviceEncryption", DWord, "1");
        }

        if (s.Uac != UacLevel.Preserve)
        {
            // Mesmos valores do controle deslizante do Windows; EnableLUA fica 1 (o UAC nunca é desligado).
            const string system = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System";
            var (consent, secure) = s.Uac switch
            {
                UacLevel.AlwaysNotify => ("2", "1"),
                UacLevel.Default => ("5", "1"),
                UacLevel.NoDimming => ("5", "0"),
                _ => ("0", "0"),
            };
            Add("security.uac", Machine, system, "EnableLUA", DWord, "1");
            Add("security.uac", Machine, system, "ConsentPromptBehaviorAdmin", DWord, consent);
            Add("security.uac", Machine, system, "PromptOnSecureDesktop", DWord, secure);
        }

        if (s.SkipPrivacyQuestions)
        {
            // ProtectYourPC = 3 vai no XML (oobeSystem); isto evita a 2ª rodada de perguntas no primeiro logon.
            Add("privacy.skipQuestions", Machine, @"SOFTWARE\Policies\Microsoft\Windows\OOBE", "DisablePrivacyExperience", DWord, "1");
        }

        if (s.DisableFindMyDevice)
        {
            Add("privacy.findMyDevice", Machine, @"SOFTWARE\Policies\Microsoft\FindMyDevice", "AllowFindMyDevice", DWord, "0");
            Add("privacy.findMyDevice", Machine, @"SOFTWARE\Microsoft\Settings\FindMyDevice", "LocationSyncEnabled", DWord, "0");
        }

        if (s.SkipSetupUpdates)
        {
            // Busca do OOBE falha logo num endereço local; o primeiro logon (FirstLogonCommands) remove estes valores.
            const string wuPolicy = @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate";
            foreach (var name in SetupUpdatesBlock.ServerValues)
            {
                Add("updates.skipSetup", Machine, wuPolicy, name, Text, SetupUpdatesBlock.LocalServer);
            }

            Add("updates.skipSetup", Machine, wuPolicy + @"\AU", "UseWUServer", DWord, "1");
        }

        if (s.BlockDriverUpdates)
        {
            // Base: Winhance "updates-driver-controls". Com liberação ao fim, o id é temporário (fora da Conferência).
            var id = s.RestoreDriverUpdatesAfterSetup ? "updates.blockDriversDuringSetup" : "updates.blockDrivers";
            Add(id, Machine, @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "ExcludeWUDriversInQualityUpdate", DWord, "1");
            Add(id, Machine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\DriverSearching", "SearchOrderConfig", DWord, "0");
            if (s.RestoreDriverUpdatesAfterSetup)
            {
                Add(id, Machine, @"SOFTWARE\WinForge", "RestoreDriverUpdates", DWord, "1");
            }
        }

        if (s.ControllerHomeIgnoresXbox)
        {
            Add("gaming.controllerHome", CurrentUser, @"Software\Microsoft\GameBar", "UseNexusForGameBarEnabled", DWord, "0");
        }

        if (s.MemoryIntegrity != MemoryIntegrityMode.Preserve)
        {
            const string hvci = @"SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity";
            Add("security.memoryIntegrity", Machine, hvci, "Enabled", DWord, s.MemoryIntegrity == MemoryIntegrityMode.Enable ? "1" : "0");
            if (s.MemoryIntegrity == MemoryIntegrityMode.Disable)
            {
                Add("security.memoryIntegrity", Machine, hvci, "EnabledBootId", DWord, "0");
                Add("security.memoryIntegrity", Machine, hvci, "WasEnabledBy", DWord, "0");
            }
        }

        if (s.DisableFastStartup)
        {
            Add("system.fastStartup", Machine, @"SYSTEM\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled", DWord, "0");
        }

        if (s.EnableLongPaths)
        {
            Add("system.longPaths", Machine, @"SYSTEM\CurrentControlSet\Control\FileSystem", "LongPathsEnabled", DWord, "1");
        }

        if (s.EnableRemoteDesktop)
        {
            Add("system.rdp", Machine, @"SYSTEM\CurrentControlSet\Control\Terminal Server", "fDenyTSConnections", DWord, "0");
            Add("system.rdp", Machine, @"SYSTEM\CurrentControlSet\Control\Terminal Server\WinStations\RDP-Tcp", "UserAuthentication", DWord, "1");
            steps.Add(ScriptStep.EnableRemoteDesktopFirewallRules);
        }

        if (s.SetRemoteSignedPolicy)
        {
            Add("system.remoteSigned", Machine, @"SOFTWARE\Microsoft\PowerShell\1\ShellIds\Microsoft.PowerShell", "ExecutionPolicy", Text, "RemoteSigned");
        }

        if (s.DisableWpbt)
        {
            Add("system.wpbt", Machine, @"SYSTEM\CurrentControlSet\Control\Session Manager", "DisableWpbtExecution", DWord, "1");
        }

        if (s.BlockHardwareApps)
        {
            Add("system.hardwareApps", Machine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Device Metadata", "PreventDeviceMetadataFromNetwork", DWord, "1");
            // Coinstaladores: programas do fabricante que rodam junto com a instalação do driver (como no unattend-generator).
            Add("system.hardwareApps", Machine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Device Installer", "DisableCoInstallers", DWord, "1");
        }

        if (s.Suggestions != SuggestionsMode.Preserve)
        {
            foreach (var name in new[]
            {
                "ContentDeliveryAllowed", "FeatureManagementEnabled", "OEMPreInstalledAppsEnabled",
                "PreInstalledAppsEnabled", "PreInstalledAppsEverEnabled", "SilentInstalledAppsEnabled",
                "SoftLandingEnabled", "SubscribedContentEnabled", "SubscribedContent-310093Enabled",
                "SubscribedContent-338387Enabled", "SubscribedContent-338388Enabled", "SubscribedContent-338389Enabled",
                "SubscribedContent-338393Enabled", "SubscribedContent-353694Enabled", "SubscribedContent-353696Enabled",
                "SubscribedContent-353698Enabled", "SystemPaneSuggestionsEnabled",
            })
            {
                // Perfil padrão (vale desde a criação) e de novo no primeiro logon: o Windows recria alguns ao criar o perfil.
                Add("content.suggestions", DefaultUser, Cdm, name, DWord, "0");
                Add("content.suggestions", CurrentUser, Cdm, name, DWord, "0");
            }

            if (s.Suggestions == SuggestionsMode.Disable)
            {
                Add("content.suggestions", Machine, @"SOFTWARE\Policies\Microsoft\Windows\CloudContent", "DisableWindowsConsumerFeatures", DWord, "1");
            }
        }

        if (s.HideEdgeFirstRun)
        {
            Add("edge.firstRun", Machine, EdgePolicy, "HideFirstRunExperience", DWord, "1");
        }

        if (s.DisableEdgeStartupBoost)
        {
            Add("edge.startupBoost", Machine, EdgeRecommended, "StartupBoostEnabled", DWord, "0");
        }

        if (s.DisableEdgeBackgroundMode)
        {
            Add("edge.background", Machine, EdgeRecommended, "BackgroundModeEnabled", DWord, "0");
        }

        // Privacidade: mesmas opções do Winhance (Diagnóstico e comentários, OneDrive).
        const string dataCollection = @"SOFTWARE\Policies\Microsoft\Windows\DataCollection";
        if (s.DisableDiagnosticData)
        {
            // Home e Pro tratam 0 como "Obrigatórios" (o mínimo): os dados opcionais deixam de ser enviados.
            Add("privacy.diagnosticData", Machine, dataCollection, "AllowTelemetry", DWord, "0");
        }

        if (s.DisableInkingTypingImprovement)
        {
            Add("privacy.inking", CurrentUser, @"Software\Microsoft\Input\TIPC", "Enabled", DWord, "0");
            Add("privacy.inking", Machine, @"SOFTWARE\Policies\Microsoft\Windows\TextInput", "AllowLinguisticDataCollection", DWord, "0");
        }

        if (s.DisableTailoredExperiences)
        {
            Add("privacy.tailored", CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", DWord, "0");
            Add("privacy.tailored", DefaultUser, @"Software\Policies\Microsoft\Windows\CloudContent", "DisableTailoredExperiencesWithDiagnosticData", DWord, "1");
        }

        if (s.DisableFeedbackRequests)
        {
            Add("privacy.feedback", DefaultUser, @"Software\Microsoft\Siuf\Rules", "NumberOfSIUFInPeriod", DWord, "0");
            Add("privacy.feedback", Machine, dataCollection, "DoNotShowFeedbackNotifications", DWord, "1");
        }

        if (s.BlockOneDriveBackup)
        {
            // Impede a oferta de backup das pastas; não desfaz um backup que já esteja ativo.
            Add("privacy.oneDriveBackup", Machine, @"SOFTWARE\Policies\Microsoft\OneDrive", "KFMBlockOptIn", DWord, "1");
        }

        // Windows Update: só o método muda; nada aqui desativa as atualizações.
        const string wu = @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate";
        const string au = wu + @"\AU";
        if (s.UpdatePolicy == UpdatePolicy.SecurityOnly)
        {
            Add("update.policy", Machine, wu, "DeferFeatureUpdates", DWord, "1");
            Add("update.policy", Machine, wu, "DeferFeatureUpdatesPeriodInDays", DWord, "365");
        }
        else if (s.UpdatePolicy == UpdatePolicy.NotifyOnly)
        {
            Add("update.policy", Machine, au, "NoAutoUpdate", DWord, "0");
            Add("update.policy", Machine, au, "AUOptions", DWord, "2");
        }

        if (s.UpdatesAsSoonAsAvailable && s.UpdatePolicy != UpdatePolicy.SecurityOnly)
        {
            Add("update.latest", Machine, @"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "IsContinuousInnovationOptedIn", DWord, "1");
        }

        if (s.PreventUpdateAutoRestart)
        {
            // Como no unattend-generator: com alguém conectado, o reinício espera o usuário.
            if (s.UpdatePolicy != UpdatePolicy.NotifyOnly)
            {
                Add("update.noAutoRestart", Machine, au, "AUOptions", DWord, "4");
            }

            Add("update.noAutoRestart", Machine, au, "NoAutoRebootWithLoggedOnUsers", DWord, "1");
            Add("update.noAutoRestart", Machine, au, "AUPowerManagement", DWord, "0");
        }

        if (s.DeliveryOptimization != DeliveryOptimizationMode.Preserve)
        {
            var mode = s.DeliveryOptimization switch
            {
                DeliveryOptimizationMode.LocalNetwork => "1",
                DeliveryOptimizationMode.LocalAndInternet => "3",
                _ => "0",
            };
            Add("update.delivery", Machine, @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode", DWord, mode);
        }

        // Jogos: mesmos valores do Winhance (padrão do Windows: 20, 2 e "Medium").
        const string multimedia = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile";
        if (s.GamingSystemResponsiveness)
        {
            Add("gaming.responsiveness", Machine, multimedia, "SystemResponsiveness", DWord, "10");
        }

        if (s.GamingCpuPriority)
        {
            Add("gaming.cpuPriority", Machine, multimedia + @"\Tasks\Games", "Priority", DWord, "6");
        }

        if (s.GamingHighScheduling)
        {
            Add("gaming.scheduling", Machine, multimedia + @"\Tasks\Games", "Scheduling Category", Text, "High");
        }

        // Inteligência artificial: cada grupo reúne as políticas do Winhance (Privacidade e segurança).
        if (s.DisableWindowsAi)
        {
            const string ai = @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI";
            const string consent = @"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore";
            const string paint = @"SOFTWARE\Policies\Microsoft\Paint";
            Add("ai.windows", Machine, @"SOFTWARE\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot", DWord, "1");
            Add("ai.windows", DefaultUser, @"Software\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot", DWord, "1");
            foreach (var name in new[] { "DisableAIDataAnalysis", "TurnOffSavingSnapshots", "DisableClickToDo", "DisableSettingsAgent",
                         "DisableAgentConnectors", "DisableAgentWorkspaces", "DisableRemoteAgentConnectors" })
            {
                Add("ai.windows", Machine, ai, name, DWord, "1");
            }

            Add("ai.windows", Machine, ai, "AllowRecallEnablement", DWord, "0");
            Add("ai.windows", Machine, ai, "AllowCopilotRuntime", DWord, "0");
            Add("ai.windows", Machine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\CopilotKey", "SetCopilotHardwareKey", Text, string.Empty);
            Add("ai.windows", DefaultUser, @"Software\Microsoft\Windows\Shell\Copilot", "IsCopilotAvailable", DWord, "0");
            Add("ai.windows", DefaultUser, @"Software\Microsoft\Windows\Shell\Copilot\BingChat", "IsUserEligible", DWord, "0");
            Add("ai.windows", Machine, consent + @"\generativeAI", "Value", Text, "Deny");
            Add("ai.windows", Machine, @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsAccessGenerativeAI", DWord, "2");
            Add("ai.windows", Machine, consent + @"\systemAIModels", "Value", Text, "Deny");
            Add("ai.windows", Machine, consent + @"\systemAIModels", "RecordUsageData", DWord, "0");
            Add("ai.windows", Machine, @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsAccessSystemAIModels", DWord, "2");
            foreach (var name in new[] { "DisableImageCreator", "DisableCocreator", "DisableGenerativeFill", "DisableGenerativeErase", "DisableRemoveBackground" })
            {
                Add("ai.windows", Machine, paint, name, DWord, "1");
            }

            Add("ai.windows", Machine, @"SOFTWARE\Policies\WindowsNotepad", "DisableAIFeatures", DWord, "1");
            Add("ai.windows", DefaultUser, @"Software\Microsoft\input\Settings", "InsightsEnabled", DWord, "0");
            Add("ai.windows", DefaultUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowCopilotNudges", DWord, "0");
        }

        if (s.DisableEdgeAi)
        {
            foreach (var name in new[] { "CopilotCDPPageContext", "CopilotPageContext", "HubsSidebarEnabled", "EdgeEntraCopilotPageContext",
                         "Microsoft365CopilotChatIconEnabled", "EdgeHistoryAISearchEnabled", "ComposeInlineEnabled", "BuiltInAIAPIsEnabled",
                         "AIGenThemesEnabled", "ShareBrowsingHistoryWithCopilotSearchAllowed" })
            {
                Add("ai.edge", Machine, EdgePolicy, name, DWord, "0");
            }

            Add("ai.edge", Machine, EdgePolicy, "GenAILocalFoundationalModelSettings", DWord, "1");
            Add("ai.edge", Machine, EdgePolicy, "DevToolsGenAiSettings", DWord, "2");
        }

        if (s.DisableOfficeAi)
        {
            const string office = @"Software\Policies\Microsoft\office\16.0\common";
            Add("ai.office", DefaultUser, office + @"\ai\training", "optionalconnectedexperiencesenabled", DWord, "0");
            Add("ai.office", DefaultUser, office + @"\privacy", "controllerconnectedservicesenabled", DWord, "2");
            Add("ai.office", DefaultUser, office + @"\privacy", "usercontentdisabled", DWord, "2");
            Add("ai.office", DefaultUser, office + @"\ai", "contentsafetyserviceenabled", DWord, "0");
            Add("ai.office", DefaultUser, @"Software\Microsoft\Office\16.0\Word\Options", "EnableCopilot", DWord, "0");
            Add("ai.office", DefaultUser, @"Software\Microsoft\Office\16.0\Excel\Options", "EnableCopilot", DWord, "0");
            foreach (var name in new[] { "EnableCopilot", "EnableCopilotNotebooks", "EnableCopilotSkittle" })
            {
                Add("ai.office", DefaultUser, @"Software\Microsoft\Office\16.0\OneNote\Options\Other", name, DWord, "0");
            }
        }

        PlanExtras(s, Add, steps);
        return (edits, steps);
    }

    /// <summary>Opções vindas da comparação com autounattends de terceiros (2026-12-04): sistema, privacidade, Edge e IA.</summary>
    private static void PlanExtras(SecuritySettings s, Action<string, RegistryHive, string, string, RegistryValueKind, string> add, List<ScriptStep> steps)
    {
        if (s.BypassHardwareRequirements)
        {
            // Os valores do LabConfig vão no windowsPE (SecurityFeatureHandler); este permite as atualizações de recursos depois.
            add("system.bypassRequirements", Machine, @"SYSTEM\Setup\MoSetup", "AllowUpgradesWithUnsupportedTPMOrCPU", DWord, "1");
        }

        if (s.PasswordsNeverExpire)
        {
            steps.Add(ScriptStep.PasswordsNeverExpire);
        }

        if (s.ShowCrashDetails)
        {
            add("system.crashDetails", Machine, @"SYSTEM\CurrentControlSet\Control\CrashControl", "DisplayParameters", DWord, "1");
        }

        if (s.DisableStorageSense)
        {
            add("system.storageSense", DefaultUser, @"Software\Microsoft\Windows\CurrentVersion\StorageSense\Parameters\StoragePolicy", "01", DWord, "0");
        }

        switch (s.SysMain)
        {
            case SysMainMode.Enable:
                steps.Add(ScriptStep.SysMainEnable);
                break;
            case SysMainMode.Disable:
                steps.Add(ScriptStep.SysMainDisable);
                break;
            case SysMainMode.ByDiskType:
                steps.Add(ScriptStep.SysMainByDiskType);
                break;
        }

        if (s.DisableTelemetryServices)
        {
            add("privacy.telemetryServices", Machine, @"SYSTEM\CurrentControlSet\Control\Session Manager\Environment", "POWERSHELL_TELEMETRY_OPTOUT", Text, "1");
            steps.Add(ScriptStep.DisableTelemetryServices);
        }

        if (s.DisableAdvertisingId)
        {
            add("privacy.advertisingId", DefaultUser, @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled", DWord, "0");
            add("privacy.advertisingId", Machine, @"SOFTWARE\Policies\Microsoft\Windows\AdvertisingInfo", "DisabledByGroupPolicy", DWord, "1");
        }

        if (s.DisableAppLaunchTracking)
        {
            add("privacy.appLaunchTracking", DefaultUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_TrackProgs", DWord, "0");
        }

        if (s.DisableLanguageListAccess)
        {
            add("privacy.languageList", CurrentUser, @"Control Panel\International\User Profile", "HttpAcceptLanguageOptOut", DWord, "1");
        }

        if (s.DisableOnlineSpeech)
        {
            add("privacy.onlineSpeech", DefaultUser, @"Software\Microsoft\Speech_OneCore\Settings\OnlineSpeechPrivacy", "HasAccepted", DWord, "0");
            add("privacy.onlineSpeech", Machine, @"SOFTWARE\Policies\Microsoft\InputPersonalization", "AllowInputPersonalization", DWord, "0");
        }

        if (s.DisableSearchHistory)
        {
            const string searchSettings = @"Software\Microsoft\Windows\CurrentVersion\SearchSettings";
            add("privacy.searchHistory", DefaultUser, searchSettings, "IsDeviceSearchHistoryEnabled", DWord, "0");
            add("privacy.searchHistory", DefaultUser, searchSettings, "IsMSACloudSearchEnabled", DWord, "0");
            add("privacy.searchHistory", DefaultUser, searchSettings, "IsAADCloudSearchEnabled", DWord, "0");
        }

        if (s.DisableSearchHighlights)
        {
            add("privacy.searchHighlights", DefaultUser, @"Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsDynamicSearchBoxEnabled", DWord, "0");
            add("privacy.searchHighlights", Machine, @"SOFTWARE\Policies\Microsoft\Windows\Windows Search", "EnableDynamicContentInWSB", DWord, "0");
        }

        if (s.DenyLocation)
        {
            add("privacy.location", Machine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\location", "Value", Text, "Deny");
        }

        if (s.DisableGameDvr)
        {
            add("privacy.gameDvr", DefaultUser, @"System\GameConfigStore", "GameDVR_Enabled", DWord, "0");
            add("privacy.gameDvr", DefaultUser, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", DWord, "0");
            add("privacy.gameDvr", Machine, @"SOFTWARE\Policies\Microsoft\Windows\GameDVR", "AllowGameDVR", DWord, "0");
        }

        // Edge: políticas documentadas da Microsoft (HKLM\SOFTWARE\Policies\Microsoft\Edge).
        if (s.DisableEdgeRecommendations)
        {
            foreach (var name in new[]
            {
                "ShowRecommendationsEnabled", "EdgeShoppingAssistantEnabled", "ShowMicrosoftRewards", "PromotionalTabsEnabled",
                "SpotlightExperiencesAndRecommendationsEnabled", "NewTabPageContentEnabled", "NewTabPageQuickLinksEnabled",
                "EdgeFollowEnabled", "EdgeCollectionsEnabled", "WalletDonationEnabled", "PersonalizeTopSitesInCustomizeSidebarEnabled",
            })
            {
                add("edge.recommendations", Machine, EdgePolicy, name, DWord, "0");
            }

            add("edge.recommendations", Machine, EdgePolicy, "NewTabPageHideDefaultTopSites", DWord, "1");
        }

        if (s.DisableEdgeTelemetry)
        {
            add("edge.telemetry", Machine, EdgePolicy, "DiagnosticData", DWord, "0");
            add("edge.telemetry", Machine, EdgePolicy, "PersonalizationReportingEnabled", DWord, "0");
            add("edge.telemetry", Machine, EdgePolicy, "UserFeedbackAllowed", DWord, "0");
            add("edge.telemetry", Machine, EdgePolicy, "ConfigureDoNotTrack", DWord, "1");
        }

        if (s.DisableEdgeSidebar)
        {
            add("edge.sidebar", Machine, EdgePolicy, "HubsSidebarEnabled", DWord, "0");
            add("edge.sidebar", Machine, EdgePolicy, "StandaloneHubsSidebarEnabled", DWord, "0");
        }

        if (s.DisableEdgeDefaultBrowserPrompt)
        {
            add("edge.defaultPrompt", Machine, EdgePolicy, "DefaultBrowserSettingEnabled", DWord, "0");
            add("edge.defaultPrompt", Machine, EdgePolicy, "DefaultBrowserSettingsCampaignEnabled", DWord, "0");
        }

        if (s.RemoveAiExtras)
        {
            // Sem TrustedInstaller nem troca de permissões: só política e tarefas agendadas.
            add("ai.extras", Machine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer", "SettingsPageVisibility", Text, "hide:aicomponents");
            steps.Add(ScriptStep.DisableAiTasks);
        }
    }
}
