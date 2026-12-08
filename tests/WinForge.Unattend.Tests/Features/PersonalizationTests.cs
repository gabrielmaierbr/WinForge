using System.Xml.Linq;
using WinForge.Core.Personalization;
using WinForge.Core.Project;
using WinForge.Unattend.Features;
using WinForge.Unattend.Features.Handlers;
using WinForge.Unattend.Personalization;
using WinForge.Unattend.Scripts;
using WinForge.Unattend.Xml;
using static WinForge.Unattend.Xml.UnattendNames;

namespace WinForge.Unattend.Tests.Features;

public class PersonalizationTests
{
    private static readonly FeatureCompiler Compiler = FeatureCompiler.CreateDefault();

    private static List<string?> CommandDescriptions(UnattendDocument doc) =>
        [.. ComponentLocator.Find(doc, Passes.Specialize, "Microsoft-Windows-Deployment", "amd64")?
            .Element(U("RunSynchronous"))?.Elements(U("RunSynchronousCommand"))
            .Select(static c => (string?)c.Element(U("Description"))) ?? []];

    [Fact]
    public void Plan_Default_IsEmpty()
    {
        Assert.Empty(PersonalizationPlanner.Plan(PersonalizationSettings.None));
        Assert.True(new WinForgeProject().Personalization.IsEmpty);
    }

    [Theory]
    [InlineData(TaskbarSearchMode.Hidden, "0")]
    [InlineData(TaskbarSearchMode.IconOnly, "1")]
    [InlineData(TaskbarSearchMode.Full, "2")]
    [InlineData(TaskbarSearchMode.Compact, "3")]
    public void Plan_TaskbarSearch_MapsToSearchboxTaskbarMode(TaskbarSearchMode mode, string expected)
    {
        var edit = Assert.Single(PersonalizationPlanner.Plan(new PersonalizationSettings { TaskbarSearch = mode }));

        Assert.Equal("SearchboxTaskbarMode", edit.Name);
        Assert.Equal(expected, edit.Value);
        // O Windows reescreve a pesquisa no primeiro logon: vai no HKCU do usuário (primeiro logon), como no Schneegans.
        Assert.Equal(RegistryHive.CurrentUser, edit.Hive);
    }

    [Fact]
    public void Plan_ExplorerOptions_UseAdvancedKeyInDefaultUser()
    {
        var edits = PersonalizationPlanner.Plan(new PersonalizationSettings { ShowFileExtensions = true, OpenExplorerToThisPc = true, AlignTaskbarLeft = true, HideTaskViewButton = true });

        Assert.All(edits, static e => Assert.Equal(RegistryHive.DefaultUser, e.Hive));
        Assert.Contains(edits, static e => e is { Name: "HideFileExt", Value: "0" });
        Assert.Contains(edits, static e => e is { Name: "LaunchTo", Value: "1" });
        Assert.Contains(edits, static e => e is { Name: "TaskbarAl", Value: "0" });
        Assert.Contains(edits, static e => e is { Name: "ShowTaskViewButton", Value: "0" });
    }

    [Fact]
    public void Plan_SetaDeAtalho_IconeVazioExpandString()
    {
        var edit = Assert.Single(PersonalizationPlanner.Plan(new PersonalizationSettings { RemoveShortcutArrow = true }));

        Assert.Equal(RegistryHive.Machine, edit.Hive);
        Assert.Equal(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Shell Icons", edit.Key);
        Assert.Equal("29", edit.Name);
        Assert.Equal(RegistryValueKind.ExpandText, edit.Kind);
        Assert.Contains("'ExpandText' { 'ExpandString' }", PersonalizationScriptBuilder.Build([edit], false), StringComparison.Ordinal);
    }

    [Fact]
    public void Plan_Widgets_IsMachinePolicy()
    {
        var edit = Assert.Single(PersonalizationPlanner.Plan(new PersonalizationSettings { DisableWidgets = true }));

        Assert.Equal(RegistryHive.Machine, edit.Hive);
        Assert.Equal(@"SOFTWARE\Policies\Microsoft\Dsh", edit.Key);
    }

    [Theory]
    [InlineData(LockKeyState.On, LockKeyState.Preserve, LockKeyState.Preserve, "1")]
    [InlineData(LockKeyState.Preserve, LockKeyState.On, LockKeyState.Preserve, "2")]
    [InlineData(LockKeyState.Off, LockKeyState.On, LockKeyState.On, "6")]
    [InlineData(LockKeyState.Off, LockKeyState.Off, LockKeyState.Off, "0")]
    public void Plan_LockKeys_CombinesBitsForUserAndLogonScreen(LockKeyState caps, LockKeyState num, LockKeyState scroll, string expected)
    {
        var edits = PersonalizationPlanner.Plan(new PersonalizationSettings { CapsLock = caps, NumLock = num, ScrollLock = scroll });

        Assert.Equal(2, edits.Count);
        Assert.All(edits, e => Assert.Equal(expected, e.Value));
        Assert.Contains(edits, static e => e.Hive == RegistryHive.LogonScreen);
    }

    [Fact]
    public void Plan_ClassicMenu_WritesDefaultValue()
    {
        var edit = Assert.Single(PersonalizationPlanner.Plan(new PersonalizationSettings { ClassicContextMenu = true }));

        Assert.Equal(string.Empty, edit.Name);
        Assert.EndsWith(@"\InprocServer32", edit.Key, StringComparison.Ordinal);
    }

    [Fact]
    public void Compile_Personalization_AddsScriptAndCommandAfterDebloat()
    {
        var project = new WinForgeProject
        {
            Debloat = new Core.Debloat.DebloatSettings(["debloat.tips"]),
            Personalization = new PersonalizationSettings { ShowFileExtensions = true, DisableStickyKeys = true },
        };

        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), project);

        Assert.True(result.Succeeded);
        Assert.Contains(result.Assets, static a => a.RelativePath == PersonalizationFeatureHandler.Script);
        Assert.Equal([DebloatFeatureHandler.CommandDescription, PersonalizationFeatureHandler.CommandDescription], CommandDescriptions(result.Document!));
    }

    [Fact]
    public void Compile_PersonalizationCleared_RemovesOnlyItsCommand()
    {
        var project = new WinForgeProject
        {
            Debloat = new Core.Debloat.DebloatSettings(["debloat.tips"]),
            Personalization = new PersonalizationSettings { HideTaskViewButton = true },
        };
        var first = Compiler.Compile(UnattendDocument.CreateEmpty(), project);

        var second = Compiler.Compile(first.Document!, project with { Personalization = PersonalizationSettings.None });

        Assert.Equal([DebloatFeatureHandler.CommandDescription], CommandDescriptions(second.Document!));
        Assert.DoesNotContain(second.Assets, static a => a.RelativePath == PersonalizationFeatureHandler.Script);
    }

    [Fact]
    public void Script_ContainsPlannedValuesAndUnloadsHive()
    {
        var edits = PersonalizationPlanner.Plan(new PersonalizationSettings { TaskbarSearch = TaskbarSearchMode.IconOnly });

        var script = PersonalizationScriptBuilder.Build(edits, removeEdgeShortcutFile: false);

        Assert.Contains("Name = 'SearchboxTaskbarMode'", script, StringComparison.Ordinal);
        Assert.Contains("reg.exe unload 'HKU\\WinForgeDefault'", script, StringComparison.Ordinal);
        Assert.DoesNotContain("Microsoft Edge.lnk", script, StringComparison.Ordinal);
        Assert.Contains("Microsoft Edge.lnk", PersonalizationScriptBuilder.Build(edits, removeEdgeShortcutFile: true), StringComparison.Ordinal);
        Assert.True(script.All(static c => c < 128), "o script deve ser ASCII");
    }
}
