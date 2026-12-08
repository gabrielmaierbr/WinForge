using System.Xml.Linq;
using WinForge.Core.Project;
using WinForge.Core.Security;
using WinForge.Unattend.Features;
using WinForge.Unattend.Features.Handlers;
using WinForge.Unattend.Personalization;
using WinForge.Unattend.Scripts;
using WinForge.Unattend.Xml;
using static WinForge.Unattend.Xml.UnattendNames;

namespace WinForge.Unattend.Tests.Features;

public class SecurityTests
{
    private static readonly FeatureCompiler Compiler = FeatureCompiler.CreateDefault();

    [Fact]
    public void Plan_Default_IsEmpty()
    {
        var (edits, steps) = SecurityPlanner.Plan(SecuritySettings.None);

        Assert.Empty(edits);
        Assert.Empty(steps);
        Assert.Empty(SecuritySettings.None.WeakeningChoices());
    }

    [Fact]
    public void Plan_RemoteDesktop_KeepsNlaAndEnablesFirewallGroup()
    {
        var (edits, steps) = SecurityPlanner.Plan(new SecuritySettings { EnableRemoteDesktop = true });

        Assert.Contains(edits, static e => e is { Name: "fDenyTSConnections", Value: "0" });
        Assert.Contains(edits, static e => e is { Name: "UserAuthentication", Value: "1" });
        Assert.Equal([ScriptStep.EnableRemoteDesktopFirewallRules], steps);
    }

    [Theory]
    [InlineData(MemoryIntegrityMode.Enable, "1")]
    [InlineData(MemoryIntegrityMode.Disable, "0")]
    public void Plan_MemoryIntegrity_WritesHvciEnabled(MemoryIntegrityMode mode, string expected)
    {
        var edit = SecurityPlanner.Plan(new SecuritySettings { MemoryIntegrity = mode }).Edits[0];

        Assert.Equal("Enabled", edit.Name);
        Assert.Equal(expected, edit.Value);
        Assert.Contains("HypervisorEnforcedCodeIntegrity", edit.Key, StringComparison.Ordinal);
    }

    [Fact]
    public void Plan_SuggestionsKeepMobile_DoesNotSetConsumerFeaturesPolicy()
    {
        var keep = SecurityPlanner.Plan(new SecuritySettings { Suggestions = SuggestionsMode.DisableKeepMobileDevices }).Edits;
        var full = SecurityPlanner.Plan(new SecuritySettings { Suggestions = SuggestionsMode.Disable }).Edits;

        Assert.DoesNotContain(keep, static e => e.Name == "DisableWindowsConsumerFeatures");
        Assert.Contains(full, static e => e.Name == "DisableWindowsConsumerFeatures");
        // Perfil padrão (novos usuários) e de novo no primeiro logon: o Windows liga ContentDeliveryAllowed ao criar o perfil.
        Assert.All(keep, static e => Assert.Contains(e.Hive, new[] { RegistryHive.DefaultUser, RegistryHive.CurrentUser }));
        Assert.Equal(keep.Count(static e => e.Hive == RegistryHive.DefaultUser), keep.Count(static e => e.Hive == RegistryHive.CurrentUser));
    }

    [Fact]
    public void Plan_EdgeAndSmartScreen_AreSeparateIds()
    {
        var edits = SecurityPlanner.Plan(new SecuritySettings { DisableSmartScreenWindows = true, DisableSmartScreenEdge = true, HideEdgeFirstRun = true }).Edits;

        Assert.Equal(["security.smartScreenWindows", "security.smartScreenEdge", "edge.firstRun"], edits.Select(static e => e.SettingId).Distinct());
        Assert.Contains(edits, static e => e.Name == "SmartScreenEnabled" && e.Value == "Off");
    }

    [Fact]
    public void WeakeningChoices_ListsOnlyRiskyOptions()
    {
        var s = new SecuritySettings { DisableSmartAppControl = true, EnableLongPaths = true, MemoryIntegrity = MemoryIntegrityMode.Enable };

        Assert.Equal(["Controle Inteligente de Aplicativos desativado"], s.WeakeningChoices());
    }

    [Fact]
    public void Validate_RemoteDesktopOnHome_IsError()
    {
        var project = new WinForgeProject
        {
            Target = new WindowsTarget(TargetArchitecture.Amd64, 26300, "Core"),
            Security = new SecuritySettings { EnableRemoteDesktop = true },
        };

        Assert.Contains(ProjectValidator.Validate(project).Issues, static i => i.Code == "system.rdp.homeUnsupported" && i.IsError);
    }

    [Fact]
    public void Validate_WeakeningChoices_IsWarning()
    {
        var project = new WinForgeProject { Security = new SecuritySettings { DisableSmartScreenWindows = true } };

        var issue = Assert.Single(ProjectValidator.Validate(project).Issues);
        Assert.Equal("security.weakened", issue.Code);
        Assert.False(issue.IsError);
    }

    [Fact]
    public void Compile_Security_AddsScriptAndCommandAfterPersonalization()
    {
        var project = new WinForgeProject
        {
            Personalization = new Core.Personalization.PersonalizationSettings { HideTaskViewButton = true },
            Security = new SecuritySettings { EnableLongPaths = true },
        };

        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), project);

        var descriptions = ComponentLocator.Find(result.Document!, Passes.Specialize, "Microsoft-Windows-Deployment", "amd64")!
            .Element(U("RunSynchronous"))!.Elements(U("RunSynchronousCommand"))
            .Select(static c => (string?)c.Element(U("Description"))).ToList();
        Assert.Equal([PersonalizationFeatureHandler.CommandDescription, SecurityFeatureHandler.CommandDescription], descriptions);
        Assert.Contains(result.Assets, static a => a.RelativePath == SecurityFeatureHandler.Script);
    }

    [Fact]
    public void Script_Rdp_UsesLanguageNeutralFirewallGroup()
    {
        var (edits, steps) = SecurityPlanner.Plan(new SecuritySettings { EnableRemoteDesktop = true });

        var script = RegistryScriptBuilder.Build("seguranca", "Security.log", edits, steps);

        Assert.Contains("Enable-NetFirewallRule -Group '@FirewallAPI.dll,-28752'", script, StringComparison.Ordinal);
        Assert.DoesNotContain("DisplayGroup", script, StringComparison.Ordinal);
        Assert.True(script.All(static c => c < 128), "o script deve ser ASCII");
    }
}
