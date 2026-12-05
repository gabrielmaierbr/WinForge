using System.Xml.Linq;
using WinForge.Core.Debloat;
using WinForge.Core.Project;
using WinForge.Unattend.Features;
using WinForge.Unattend.Features.Handlers;
using WinForge.Unattend.Scripts;
using WinForge.Unattend.Tests.Fixtures;
using WinForge.Unattend.Xml;
using static WinForge.Unattend.Xml.UnattendNames;

namespace WinForge.Unattend.Tests.Features;

public class DebloatAndEditionHandlerTests
{
    private static readonly FeatureCompiler Compiler = FeatureCompiler.CreateDefault();

    private static WinForgeProject WithDebloat(params string[] ids) => new() { Debloat = new DebloatSettings(ids) };

    private static List<XElement> Commands(UnattendDocument doc) =>
        [.. ComponentLocator.Find(doc, Passes.Specialize, "Microsoft-Windows-Deployment", "amd64")?
            .Element(U("RunSynchronous"))?.Elements(U("RunSynchronousCommand")) ?? []];

    [Fact]
    public void Compile_NoDebloat_NoAssetsAndNoCommand()
    {
        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), new WinForgeProject());

        Assert.Empty(result.Assets);
        Assert.False(result.RequiresMediaAssets);
        Assert.Empty(Commands(result.Document!));
    }

    [Fact]
    public void Compile_Debloat_AddsScriptAssetAndSingleSpecializeCommand()
    {
        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), WithDebloat("debloat.calculator", "debloat.xboxApps"));

        Assert.True(result.Succeeded);
        var asset = Assert.Single(result.Assets);
        Assert.Equal(@"Scripts\Debloat.ps1", asset.RelativePath);
        var command = Assert.Single(Commands(result.Document!));
        Assert.Equal(DebloatFeatureHandler.CommandDescription, (string?)command.Element(U("Description")));
        Assert.Equal("1", (string?)command.Element(U("Order")));
        Assert.Contains(@"%SystemDrive%\WinForgeDeployment\Scripts\Debloat.ps1", (string?)command.Element(U("Path")), StringComparison.Ordinal);
        Assert.DoesNotContain(result.Report.Issues, static i => i.Code == "debloat.requiresMedia");
    }

    [Fact]
    public void Compile_DebloatOnImported_KeepsThirdPartyCommandAndUsesNextOrder()
    {
        var source = UnattendReader.Parse(Samples.ImportedWithExtensions);

        var result = Compiler.Compile(source, WithDebloat("debloat.tips"));

        var commands = Commands(result.Document!);
        Assert.Equal(2, commands.Count);
        Assert.Contains("echo exemplo", (string?)commands[0].Element(U("Path")), StringComparison.Ordinal);
        Assert.Equal("2", (string?)commands[1].Element(U("Order")));
    }

    [Fact]
    public void Compile_TwiceThenDeselect_IsIdempotentAndRemovesOwnCommandOnly()
    {
        var source = UnattendReader.Parse(Samples.ImportedWithExtensions);
        var first = Compiler.Compile(source, WithDebloat("debloat.tips"));
        var second = Compiler.Compile(first.Document!, WithDebloat("debloat.tips", "debloat.news"));

        Assert.Equal(2, Commands(second.Document!).Count);

        var cleared = Compiler.Compile(second.Document!, new WinForgeProject());

        var remaining = Assert.Single(Commands(cleared.Document!));
        Assert.Contains("echo exemplo", (string?)remaining.Element(U("Path")), StringComparison.Ordinal);
        Assert.Empty(cleared.Assets);
    }

    [Fact]
    public void Script_ContainsOnlySelectedIdentifiers()
    {
        var script = DebloatScriptBuilder.Build(DebloatCatalog.Resolve(["debloat.calculator", "debloat.internetExplorer", "debloat.recall"]));

        Assert.Contains("'Microsoft.WindowsCalculator'", script, StringComparison.Ordinal);
        Assert.Contains("'Browser.InternetExplorer'", script, StringComparison.Ordinal);
        Assert.Contains("$features = @('Recall')", script, StringComparison.Ordinal);
        Assert.DoesNotContain("Microsoft.WindowsStore", script, StringComparison.Ordinal);
        Assert.DoesNotContain("OneDriveSetup", script, StringComparison.Ordinal);
        Assert.DoesNotContain("*", script.Split("\r\n").Where(static l => l.StartsWith('$')).Aggregate(string.Empty, string.Concat), StringComparison.Ordinal);
    }

    [Fact]
    public void Script_OneDrive_EnablesDefaultProfileCleanup()
    {
        var script = DebloatScriptBuilder.Build(DebloatCatalog.Resolve(["debloat.oneDrive"]));

        Assert.Contains("'OneDriveSetup' /f", script, StringComparison.Ordinal);
        Assert.Contains(@"System32\OneDriveSetup.exe", script, StringComparison.Ordinal);
        Assert.Contains("$packages = @()", script, StringComparison.Ordinal);
    }

    [Fact]
    public void Script_ComandosIguaisAoSchneegans()
    {
        var script = DebloatScriptBuilder.Build(DebloatCatalog.Resolve(["debloat.calculator", "debloat.recall", "debloat.paint"]));

        Assert.Contains("Remove-AppxProvisionedPackage -AllUsers -Online", script, StringComparison.Ordinal);
        Assert.Contains("($_.Name -split '~')[0] -eq $name", script, StringComparison.Ordinal);
        Assert.Contains("-Remove -NoRestart", script, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("debloat.teams", "ConfigureChatAutoInstall")]
    [InlineData("debloat.outlook", @"UScheduler_Oobe\OutlookUpdate")]
    [InlineData("debloat.devHome", @"UScheduler_Oobe\DevHomeUpdate")]
    [InlineData("debloat.copilot", "TurnOffWindowsCopilot")]
    [InlineData("debloat.copilot", "Microsoft.Windows.Ai.Copilot.Provider")]
    [InlineData("debloat.notepadModern", "txtfilelegacy")]
    [InlineData("debloat.internetExplorer", @"LowRegistry\Audio\PolicyConfig\PropertyStore")]
    public void Script_PassosExtras(string id, string expected)
    {
        Assert.Contains(expected, DebloatScriptBuilder.Build(DebloatCatalog.Resolve([id])), StringComparison.Ordinal);
    }

    [Fact]
    public void Compile_Edition_WritesImageIndexInWindowsPe()
    {
        var project = new WinForgeProject { SourceIso = new SourceIsoSettings(@"C:\x.iso", 4, "Windows 11 Pro") };

        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), project);
        var again = Compiler.Compile(result.Document!, project);

        var metadata = ComponentLocator.Find(again.Document!, Passes.WindowsPE, Components.Setup, "amd64")!
            .Element(U("ImageInstall"))!.Element(U("OSImage"))!.Element(U("InstallFrom"))!.Elements(U("MetaData")).ToList();
        var single = Assert.Single(metadata);
        Assert.Equal("/IMAGE/INDEX", (string?)single.Element(U("Key")));
        Assert.Equal("4", (string?)single.Element(U("Value")));
        Assert.Equal("add", (string?)single.Attribute(Wcm + "action"));
    }

    [Fact]
    public void Compile_NoEdition_DoesNotTouchSetupComponent()
    {
        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), new WinForgeProject());

        // O componente existe só para aceitar os termos de licença (OobeFeatureHandler).
        var setup = ComponentLocator.Find(result.Document!, Passes.WindowsPE, Components.Setup, "amd64")!;
        Assert.Null(setup.Element(U("ImageInstall")));
        Assert.Null(setup.Element(U("UserData"))!.Element(U("ProductKey")));
    }
}
