using System.Xml;
using System.Xml.Linq;
using WinForge.Core.Applications;
using WinForge.Core.Deployment;
using WinForge.Core.Personalization;
using WinForge.Core.Project;
using WinForge.Core.Security;
using WinForge.Unattend.Features;
using WinForge.Unattend.Features.Handlers;
using WinForge.Unattend.Personalization;
using WinForge.Unattend.Scripts;
using WinForge.Unattend.Xml;
using static WinForge.Unattend.Xml.UnattendNames;

namespace WinForge.Unattend.Tests.Features;

/// <summary>Opções vindas da comparação com autounattends de terceiros (2026-12-04).</summary>
public class ThirdPartyExtrasTests
{
    private static readonly FeatureCompiler Compiler = FeatureCompiler.CreateDefault();

    private static List<string?> WindowsPeDescriptions(UnattendDocument document) =>
        ComponentLocator.Find(document, Passes.WindowsPE, Components.Setup, "amd64")?
            .Element(U("RunSynchronous"))?.Elements(U("RunSynchronousCommand"))
            .Select(static c => (string?)c.Element(U("Description"))).ToList() ?? [];

    [Fact]
    public void Compile_BypassRequirements_AddsLabConfigInWindowsPe()
    {
        var project = new WinForgeProject { Security = new SecuritySettings { BypassHardwareRequirements = true } };

        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), project);

        var commands = ComponentLocator.Find(result.Document!, Passes.WindowsPE, Components.Setup, "amd64")!
            .Element(U("RunSynchronous"))!.Elements(U("RunSynchronousCommand")).Select(static c => (string)c.Element(U("Path"))!).ToList();
        Assert.Equal(3, commands.Count);
        Assert.All(commands, static c => Assert.Contains(@"HKLM\SYSTEM\Setup\LabConfig", c, StringComparison.Ordinal));
        Assert.Contains(commands, static c => c.Contains("BypassTPMCheck", StringComparison.Ordinal));
        Assert.Contains(SecurityPlanner.Plan(project.Security).Edits, static e => e.Name == "AllowUpgradesWithUnsupportedTPMOrCPU");
    }

    [Fact]
    public void Compile_BypassUnchecked_RemovesOwnCommandsKeepsOthers()
    {
        var first = Compiler.Compile(UnattendDocument.CreateEmpty(), new WinForgeProject { Security = new SecuritySettings { BypassHardwareRequirements = true } });
        var list = ComponentLocator.Find(first.Document!, Passes.WindowsPE, Components.Setup, "amd64")!.Element(U("RunSynchronous"))!;
        list.Add(new XElement(U("RunSynchronousCommand"), new XElement(U("Order"), "9"), new XElement(U("Description"), "terceiro"), new XElement(U("Path"), "cmd.exe")));

        var second = Compiler.Compile(first.Document!, new WinForgeProject());

        Assert.Equal(["terceiro"], WindowsPeDescriptions(second.Document!));
    }

    [Fact]
    public void Compile_Default_NoWindowsPeCommands()
    {
        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), new WinForgeProject());

        Assert.Empty(WindowsPeDescriptions(result.Document!));
    }

    [Fact]
    public void Plan_PrivacyExtras_EachOptionHasOwnId()
    {
        var settings = new SecuritySettings
        {
            DisableAdvertisingId = true, DisableAppLaunchTracking = true, DisableLanguageListAccess = true, DisableOnlineSpeech = true,
            DisableSearchHistory = true, DisableSearchHighlights = true, DenyLocation = true, DisableGameDvr = true,
            DisableEdgeRecommendations = true, DisableEdgeTelemetry = true, DisableEdgeSidebar = true, DisableEdgeDefaultBrowserPrompt = true,
            ShowCrashDetails = true, DisableStorageSense = true,
        };

        var ids = SecurityPlanner.Plan(settings).Edits.Select(static e => e.SettingId).Distinct().ToList();

        Assert.Equal(14, ids.Count);
        Assert.All(ids, static id => Assert.Contains(id, SettingLabels.KnownIds));
    }

    [Theory]
    [InlineData(SysMainMode.Enable, ScriptStep.SysMainEnable)]
    [InlineData(SysMainMode.Disable, ScriptStep.SysMainDisable)]
    [InlineData(SysMainMode.ByDiskType, ScriptStep.SysMainByDiskType)]
    public void Plan_SysMain_AddsStep(SysMainMode mode, ScriptStep expected)
    {
        var (edits, steps) = SecurityPlanner.Plan(new SecuritySettings { SysMain = mode });

        Assert.Empty(edits);
        Assert.Equal([expected], steps);
    }

    [Fact]
    public void Script_TelemetryAndSysMain_UseServiceCmdletsAndAscii()
    {
        var (edits, steps) = SecurityPlanner.Plan(new SecuritySettings
        {
            DisableTelemetryServices = true, SysMain = SysMainMode.ByDiskType, PasswordsNeverExpire = true, RemoveAiExtras = true,
        });

        var script = RegistryScriptBuilder.Build("seguranca", "Security.log", edits, steps);

        Assert.Contains("Set-Service -Name $svc -StartupType Disabled", script, StringComparison.Ordinal);
        Assert.Contains("'DiagTrack', 'dmwappushservice'", script, StringComparison.Ordinal);
        Assert.Contains("$sysMain = 'auto'", script, StringComparison.Ordinal);
        Assert.Contains("Get-PhysicalDisk", script, StringComparison.Ordinal);
        Assert.Contains("'/maxpwage:UNLIMITED'", script, StringComparison.Ordinal);
        Assert.Contains(@"\Microsoft\Windows\WindowsAI\*", script, StringComparison.Ordinal);
        Assert.Contains(edits, static e => e is { Name: "SettingsPageVisibility", Value: "hide:aicomponents" });
        Assert.All(script, static ch => Assert.True(ch < 128, $"não ASCII: {ch}"));
    }

    [Fact]
    public void Plan_GalleryAndEmptyPins_WriteExpectedValues()
    {
        var edits = PersonalizationPlanner.Plan(new PersonalizationSettings { HideExplorerGallery = true, EmptyStartPins = true });

        Assert.Contains(edits, static e => e is { SettingId: "explorer.gallery", Name: "System.IsPinnedToNameSpaceTree", Value: "0", Hive: RegistryHive.DefaultUser });
        Assert.Contains(edits, static e => e is { SettingId: "start.emptyPins", Name: "ConfigureStartPins", Value: """{"pinnedList":[]}""" });
    }

    [Fact]
    public void Compile_NetFx3_AddsScriptFromInstallMedia()
    {
        var project = new WinForgeProject { Applications = ApplicationsSettings.None with { InstallNetFx3 = true } };

        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), project);

        var asset = Assert.Single(result.Assets, static a => a.RelativePath == NetFx3FeatureHandler.Script);
        Assert.Contains("/FeatureName:NetFx3", NetFx3FeatureHandler.BuildScript(), StringComparison.Ordinal);
        Assert.Contains("/LimitAccess", NetFx3FeatureHandler.BuildScript(), StringComparison.Ordinal);
        Assert.Contains(@"sources\sxs", NetFx3FeatureHandler.BuildScript(), StringComparison.Ordinal);
        // Cópia no disco primeiro: com Ventoy a mídia some depois do 1º reinício.
        Assert.True(NetFx3FeatureHandler.BuildScript().IndexOf(@"WinForgeDeployment\sxs", StringComparison.Ordinal)
            < NetFx3FeatureHandler.BuildScript().IndexOf("Get-PSDrive", StringComparison.Ordinal));
        Assert.NotNull(asset);
    }

    [Fact]
    public void Compile_NetFx3Off_NoScript()
    {
        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), new WinForgeProject());

        Assert.DoesNotContain(result.Assets, static a => a.RelativePath == NetFx3FeatureHandler.Script);
    }

    [Fact]
    public void Parse_BareAmpersandInScript_ExplainsLineAndEscape()
    {
        const string text = "<?xml version=\"1.0\"?>\n<unattend xmlns=\"urn:schemas-microsoft-com:unattend\">\n<File>takeown /f x && icacls x</File>\n</unattend>";

        var ex = Assert.Throws<UnattendFormatException>(() => UnattendReader.Parse(text));

        Assert.Contains("linha 3", ex.Message, StringComparison.Ordinal);
        Assert.Contains("&amp;", ex.Message, StringComparison.Ordinal);
        Assert.IsType<XmlException>(ex.InnerException);
    }

    [Fact]
    public void Parse_EscapedAmpersand_IsAccepted()
    {
        const string text = "<unattend xmlns=\"urn:schemas-microsoft-com:unattend\"><File>a &amp;&amp; b &#38; c</File></unattend>";

        Assert.NotNull(UnattendReader.Parse(text));
    }
}
