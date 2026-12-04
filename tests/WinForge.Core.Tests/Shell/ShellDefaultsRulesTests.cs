using WinForge.Core.Shell;

namespace WinForge.Core.Tests.Shell;

public sealed class ShellDefaultsRulesTests
{
    private static readonly string[] Roots = [@"C:\ProgramData\Microsoft\Windows\Start Menu\Programs", @"C:\Users\Ana\AppData\Roaming\Microsoft\Windows\Start Menu\Programs"];

    [Theory]
    [InlineData(@"C:\ProgramData\Microsoft\Windows\Start Menu\Programs\Firefox.lnk", true)]
    [InlineData(@"C:\Users\Ana\AppData\Roaming\Microsoft\Windows\Start Menu\Programs\Pasta\App.lnk", true)]
    [InlineData(@"C:\Temp\Firefox.lnk", false)]
    [InlineData(@"C:\ProgramData\Microsoft\Windows\Start Menu\Programs\Firefox.exe", false)]
    [InlineData(@"C:\ProgramData\Microsoft\Windows\Start Menu\Programs\..\x.lnk", false)]
    [InlineData(@"C:\ProgramData\Microsoft\Windows\Start Menu\Programs\a""b.lnk", false)]
    [InlineData("", false)]
    public void IsPinnable_Paths(string path, bool expected) => Assert.Equal(expected, ShellDefaultsRules.IsPinnable(path, Roots));

    [Theory]
    [InlineData("Uninstall Firefox", true)]
    [InlineData("Desinstalar AnyDesk", true)]
    [InlineData("Google Chrome", false)]
    public void IsNoise_Names(string name, bool expected) => Assert.Equal(expected, ShellDefaultsRules.IsNoise(name));

    [Fact]
    public void EnvironmentForm_CommonAndUser_UsesVariables()
    {
        Assert.Equal(@"%ALLUSERSPROFILE%\Microsoft\Windows\Start Menu\Programs\Firefox.lnk",
            ShellDefaultsRules.EnvironmentForm(@"C:\ProgramData\Microsoft\Windows\Start Menu\Programs\Firefox.lnk"));
        Assert.Equal(@"%APPDATA%\Microsoft\Windows\Start Menu\Programs\App.lnk",
            ShellDefaultsRules.EnvironmentForm(@"C:\Users\Ana\AppData\Roaming\Microsoft\Windows\Start Menu\Programs\App.lnk"));
    }

    [Fact]
    public void BuildTaskbarLayout_EscapesAndLimits()
    {
        var links = Enumerable.Range(0, 12).Select(static i => $@"C:\ProgramData\Microsoft\Windows\Start Menu\Programs\A&B {i}.lnk").ToList();

        var xml = ShellDefaultsRules.BuildTaskbarLayout(links);

        Assert.Contains("PinListPlacement=\"Replace\"", xml, StringComparison.Ordinal);
        Assert.Contains(@"%ALLUSERSPROFILE%\Microsoft\Windows\Start Menu\Programs\A&amp;B 0.lnk", xml, StringComparison.Ordinal);
        Assert.Equal(ShellDefaultsRules.MaxTaskbarPins, xml.Split("<taskbar:DesktopApp ").Length - 1);
        _ = System.Xml.Linq.XDocument.Parse(xml);
    }

    [Fact]
    public void BuildStartPins_ValidJson()
    {
        var json = ShellDefaultsRules.BuildStartPins([@"C:\ProgramData\Microsoft\Windows\Start Menu\Programs\Firefox.lnk"]);

        using var doc = System.Text.Json.JsonDocument.Parse(json);
        Assert.Equal(@"%ALLUSERSPROFILE%\Microsoft\Windows\Start Menu\Programs\Firefox.lnk",
            doc.RootElement.GetProperty("pinnedList")[0].GetProperty("desktopAppLink").GetString());
    }

    [Fact]
    public void Candidates_OnlyAppsWithMainAssociation()
    {
        var chrome = new RegisteredApp("Chrome", new Dictionary<string, string> { ["https"] = "ChromeHTML", [".pdf"] = "ChromeHTML" });
        var acrobat = new RegisteredApp("Acrobat", new Dictionary<string, string> { [".pdf"] = "Acro" });
        var browser = ShellDefaultsRules.Categories.Single(static c => c.Id == "browser");

        Assert.Equal([chrome], ShellDefaultsRules.Candidates(browser, [acrobat, chrome]));
    }

    [Fact]
    public void BuildDefaultAssociations_OnlyKnownProgIds()
    {
        var chrome = new RegisteredApp("Chrome", new Dictionary<string, string> { ["https"] = "ChromeHTML", ["http"] = "ChromeHTML" });
        var browser = ShellDefaultsRules.Categories.Single(static c => c.Id == "browser");

        var xml = ShellDefaultsRules.BuildDefaultAssociations([new DefaultAppChoice(browser, chrome)]);

        var doc = System.Xml.Linq.XDocument.Parse(xml);
        var ids = doc.Root!.Elements("Association").Select(static e => e.Attribute("Identifier")!.Value).ToList();
        Assert.Equal(["https", "http"], ids);
    }
}
