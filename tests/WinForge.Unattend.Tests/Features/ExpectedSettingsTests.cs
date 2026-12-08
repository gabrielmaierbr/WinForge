using WinForge.Core.Deployment;
using WinForge.Core.Personalization;
using WinForge.Core.Project;
using WinForge.Core.Security;
using WinForge.Unattend.Features;
using WinForge.Unattend.Features.Handlers;
using WinForge.Unattend.Personalization;
using WinForge.Unattend.Xml;

namespace WinForge.Unattend.Tests.Features;

public class ExpectedSettingsTests
{
    [Fact]
    public void Build_RepetidoERunOnce_UltimoValeERunOnceFora()
    {
        var manifest = ExpectedSettingsFeatureHandler.Build(
        [
            new RegistryEdit("update.policy", RegistryHive.Machine, @"SOFTWARE\WU\AU", "AUOptions", RegistryValueKind.DWord, "2"),
            new RegistryEdit("update.noAutoRestart", RegistryHive.Machine, @"software\wu\au", "auoptions", RegistryValueKind.DWord, "4"),
            new RegistryEdit("desktop.edgeShortcut", RegistryHive.DefaultUser, @"Software\Microsoft\Windows\CurrentVersion\RunOnce", "X", RegistryValueKind.Text, "cmd"),
            new RegistryEdit("desktop.shortcutArrow", RegistryHive.Machine, @"SOFTWARE\Shell Icons", "29", RegistryValueKind.ExpandText, "%SystemRoot%"),
        ]);

        Assert.Equal(2, manifest.Values.Count);
        Assert.Equal("4", manifest.Values[0].Value);
        Assert.Equal("expandText", manifest.Values[1].Kind);
        Assert.DoesNotContain(manifest.Values, static v => v.Key.EndsWith("RunOnce", StringComparison.Ordinal));
    }

    [Fact]
    public void Compile_ComAjustes_GravaListaEsperada()
    {
        var project = new WinForgeProject
        {
            Personalization = new PersonalizationSettings { ShowFileExtensions = true },
            Security = new SecuritySettings { PreventUpdateAutoRestart = true },
        };

        var result = FeatureCompiler.CreateDefault().Compile(UnattendDocument.CreateEmpty(), project);

        var json = result.Assets.Single(static a => a.RelativePath == ExpectedSettingsManifest.FileName).Content;
        Assert.Contains("\"hive\": \"currentUser\"", json, StringComparison.Ordinal);
        Assert.Contains("\"hive\": \"machine\"", json, StringComparison.Ordinal);
        Assert.Contains("NoAutoRebootWithLoggedOnUsers", json, StringComparison.Ordinal);
    }

    [Fact]
    public void Compile_SemAjustes_SemLista()
    {
        var result = FeatureCompiler.CreateDefault().Compile(UnattendDocument.CreateEmpty(), new WinForgeProject());

        Assert.DoesNotContain(result.Assets, static a => a.RelativePath == ExpectedSettingsManifest.FileName);
    }

    [Fact]
    public void SettingLabels_TodoIdDosPlanejadoresTemNome()
    {
        var all = PersonalizationPlanner.Plan(new PersonalizationSettings
            {
                ShowFileExtensions = true, OpenExplorerToThisPc = true, ClassicContextMenu = true, DisableMouseAcceleration = true,
                RemoveShortcutArrow = true, RemoveEdgeDesktopShortcut = true, HideStartRecommended = true, AlignTaskbarLeft = true, HideTaskViewButton = true,
                DisableWidgets = true, ShowEndTaskInTaskbar = true, DisableWebSearch = true, DisableStickyKeys = true,
            })
            .Concat(SecurityPlanner.Plan(new SecuritySettings
            {
                DisableSmartAppControl = true, DisableSmartScreenWindows = true, DisableSmartScreenEdge = true, PreventDeviceEncryption = true,
                MemoryIntegrity = MemoryIntegrityMode.Enable, DisableFastStartup = true, EnableLongPaths = true, EnableRemoteDesktop = true,
                SetRemoteSignedPolicy = true, DisableWpbt = true, BlockHardwareApps = true, Suggestions = SuggestionsMode.Disable,
                HideEdgeFirstRun = true, DisableEdgeStartupBoost = true, DisableEdgeBackgroundMode = true, GamingSystemResponsiveness = true,
                GamingCpuPriority = true, GamingHighScheduling = true, DisableWindowsAi = true, DisableEdgeAi = true, DisableOfficeAi = true,
                DisableDiagnosticData = true, DisableInkingTypingImprovement = true, DisableTailoredExperiences = true, DisableFeedbackRequests = true,
                BlockOneDriveBackup = true, UpdatePolicy = UpdatePolicy.NotifyOnly, UpdatesAsSoonAsAvailable = true, PreventUpdateAutoRestart = true,
                DeliveryOptimization = DeliveryOptimizationMode.LocalNetwork, Uac = UacLevel.NoDimming, SkipPrivacyQuestions = true,
                DisableFindMyDevice = true, BlockDriverUpdates = true, ControllerHomeIgnoresXbox = true,
            }).Edits);

        Assert.All(ExpectedSettingsFeatureHandler.Build(all).Values, static v => Assert.Contains(v.SettingId, SettingLabels.KnownIds));
    }
}
