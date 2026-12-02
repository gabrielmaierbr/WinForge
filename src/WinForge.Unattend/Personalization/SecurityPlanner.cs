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
            Add("security.smartScreenWindows", Machine, @"SOFTWARE\Policies\Microsoft\Windows\System", "EnableSmartScreen", DWord, "0");
        }

        if (s.DisableSmartScreenEdge)
        {
            Add("security.smartScreenEdge", Machine, EdgePolicy, "SmartScreenEnabled", DWord, "0");
        }

        if (s.PreventDeviceEncryption)
        {
            Add("security.deviceEncryption", Machine, @"SYSTEM\CurrentControlSet\Control\BitLocker", "PreventDeviceEncryption", DWord, "1");
        }

        if (s.MemoryIntegrity != MemoryIntegrityMode.Preserve)
        {
            Add("security.memoryIntegrity", Machine, @"SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity",
                "Enabled", DWord, s.MemoryIntegrity == MemoryIntegrityMode.Enable ? "1" : "0");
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
            Add("system.hardwareApps", Machine, @"SOFTWARE\Policies\Microsoft\Windows\Device Metadata", "PreventDeviceMetadataFromNetwork", DWord, "1");
        }

        if (s.Suggestions != SuggestionsMode.Preserve)
        {
            foreach (var name in new[]
            {
                "SilentInstalledAppsEnabled", "SystemPaneSuggestionsEnabled", "SoftLandingEnabled",
                "SubscribedContent-338388Enabled", "SubscribedContent-338389Enabled",
                "SubscribedContent-353694Enabled", "SubscribedContent-353696Enabled",
                "OemPreInstalledAppsEnabled", "PreInstalledAppsEnabled", "PreInstalledAppsEverEnabled",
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
            Add("edge.startupBoost", Machine, EdgePolicy, "StartupBoostEnabled", DWord, "0");
        }

        if (s.DisableEdgeBackgroundMode)
        {
            Add("edge.background", Machine, EdgePolicy, "BackgroundModeEnabled", DWord, "0");
        }

        return (edits, steps);
    }
}
