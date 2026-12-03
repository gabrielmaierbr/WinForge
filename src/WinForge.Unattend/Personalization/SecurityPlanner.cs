using WinForge.Core.Security;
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
                Add("content.suggestions", DefaultUser, Cdm, name, DWord, "0");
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

        return (edits, steps);
    }
}
