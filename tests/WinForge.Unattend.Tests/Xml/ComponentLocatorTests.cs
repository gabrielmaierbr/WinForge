using WinForge.Unattend.Tests.Fixtures;
using WinForge.Unattend.Xml;
using static WinForge.Unattend.Xml.UnattendNames;

namespace WinForge.Unattend.Tests.Xml;

public class ComponentLocatorTests
{
    [Fact]
    public void GetOrCreate_ExistingComponent_ReturnsSameAndDoesNotDuplicate()
    {
        var doc = UnattendReader.Parse(Samples.ImportedWithExtensions);

        var shell = ComponentLocator.GetOrCreate(doc, Passes.Specialize, Components.ShellSetup, "amd64");

        Assert.Equal("ANTIGO-01", shell.Element(U("ComputerName"))!.Value);
        Assert.Single(doc.FindSettings(Passes.Specialize)!.Elements(U("component")),
            c => (string?)c.Attribute("name") == Components.ShellSetup);
    }

    [Fact]
    public void GetOrCreate_OtherArchitecture_CreatesSeparateComponent()
    {
        var doc = UnattendReader.Parse(Samples.ImportedWithExtensions);

        ComponentLocator.GetOrCreate(doc, Passes.Specialize, Components.ShellSetup, "arm64");

        Assert.Equal(2, doc.FindSettings(Passes.Specialize)!.Elements(U("component"))
            .Count(c => (string?)c.Attribute("name") == Components.ShellSetup));
    }

    [Fact]
    public void GetOrCreateSettings_AnyCreationOrder_KeepsCanonicalPassOrder()
    {
        var doc = UnattendReader.Parse(Samples.ImportedWithExtensions);

        doc.GetOrCreateSettings(Passes.OobeSystem);
        doc.GetOrCreateSettings(Passes.WindowsPE);

        var passes = doc.Root.Elements(U("settings")).Select(s => (string)s.Attribute("pass")!).ToArray();
        Assert.Equal(new[] { Passes.WindowsPE, Passes.Specialize, Passes.OobeSystem }, passes);
        Assert.Equal("Extensions", doc.Root.Elements().Last().Name.LocalName);
    }

    [Fact]
    public void GetOrCreate_NewComponent_HasStandardAttributes()
    {
        var doc = UnattendDocument.CreateEmpty();

        var c = ComponentLocator.GetOrCreate(doc, Passes.WindowsPE, Components.InternationalCoreWinPE, "amd64");

        Assert.Equal(PublicKeyToken, (string?)c.Attribute("publicKeyToken"));
        Assert.Equal("neutral", (string?)c.Attribute("language"));
        Assert.Equal("nonSxS", (string?)c.Attribute("versionScope"));
        Assert.Equal("windowsPE", (string?)c.Parent!.Attribute("pass"));
    }
}
