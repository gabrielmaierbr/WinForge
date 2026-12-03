using System.Diagnostics;
using System.Xml.Linq;
using WinForge.Core.Personalization;
using WinForge.Core.Project;
using WinForge.Core.Security;
using WinForge.Unattend.Features;
using WinForge.Unattend.Features.Handlers;
using WinForge.Unattend.Output;
using WinForge.Unattend.Xml;
using static WinForge.Unattend.Xml.UnattendNames;

namespace WinForge.Unattend.Tests.Features;

public class StandaloneXmlTests
{
    private static readonly FeatureCompiler Compiler = FeatureCompiler.CreateDefault();

    private static WinForgeProject WithScripts() => new()
    {
        Security = new SecuritySettings { EnableLongPaths = true },
        Personalization = new PersonalizationSettings { ShowFileExtensions = true, DesktopWallpaper = "https://example.com/fundo.png" },
    };

    private static List<XElement> Commands(UnattendDocument doc) =>
        [.. doc.Xml.Descendants(U("RunSynchronousCommand"))];

    [Fact]
    public void Embed_WithScripts_AddsFilesAndExtractFirst()
    {
        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), WithScripts());
        var doc = StandaloneXml.Embed(result.Document!, result.Assets, "amd64");

        var files = doc.Root.Element(StandaloneXml.Ns + "Extensions")!.Elements(StandaloneXml.Ns + "File").Select(static f => (string)f.Attribute("path")!).ToList();
        Assert.Contains(SecurityFeatureHandler.Script, files);
        Assert.Contains(WallpaperFeatureHandler.Script, files);

        var commands = Commands(doc);
        var first = commands.Single(static c => (string?)c.Element(U("Order")) == "1");
        Assert.Equal(StandaloneXml.ExtractDescription, (string?)first.Element(U("Description")));
        Assert.Equal(commands.Count, commands.Select(static c => (string?)c.Element(U("Order"))).Distinct().Count());
        Assert.True(StandaloneXml.ExtractCommand.Length < 256);
    }

    [Fact]
    public void Embed_Twice_DoesNotDuplicate()
    {
        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), WithScripts());
        var once = StandaloneXml.Embed(result.Document!, result.Assets, "amd64");
        var twice = StandaloneXml.Embed(once, result.Assets, "amd64");

        Assert.Single(twice.Root.Elements(StandaloneXml.Ns + "Extensions"));
        Assert.Single(Commands(twice), static c => (string?)c.Element(U("Description")) == StandaloneXml.ExtractDescription);
    }

    [Fact]
    public void Embed_NoAssets_LeavesNoExtractCommand()
    {
        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), new WinForgeProject());
        var doc = StandaloneXml.Embed(result.Document!, result.Assets, "amd64");

        Assert.Null(doc.Root.Element(StandaloneXml.Ns + "Extensions"));
        Assert.DoesNotContain(Commands(doc), static c => (string?)c.Element(U("Description")) == StandaloneXml.ExtractDescription);
    }

    [Fact]
    public void Compile_ImportedStandaloneXml_StripsEmbeddedFiles()
    {
        var first = Compiler.Compile(UnattendDocument.CreateEmpty(), WithScripts());
        var exported = StandaloneXml.Embed(first.Document!, first.Assets, "amd64");

        var again = Compiler.Compile(exported, WithScripts());

        Assert.Null(again.Document!.Root.Element(StandaloneXml.Ns + "Extensions"));
        Assert.DoesNotContain(Commands(again.Document), static c => (string?)c.Element(U("Description")) == StandaloneXml.ExtractDescription);
    }

    /// <summary>Roda o comando de extração num PowerShell real, com SystemDrive/windir apontando para uma pasta temporária.</summary>
    [Fact]
    public void ExtractCommand_RealPowerShell_WritesScriptsWithBom()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), WithScripts());
        var doc = StandaloneXml.Embed(result.Document!, result.Assets, "amd64");
        var temp = Path.Combine(Path.GetTempPath(), "wf-extract-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var panther = Path.Combine(temp, "Windows", "Panther");
            Directory.CreateDirectory(panther);
            File.WriteAllText(Path.Combine(panther, "unattend.xml"), UnattendWriter.ToText(doc), new System.Text.UTF8Encoding(false));

            var path = StandaloneXml.ExtractCommand;
            var args = path[(path.IndexOf("-Command \"", StringComparison.Ordinal) + 10)..^1];
            var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
            };
            foreach (var a in new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-Command", args })
            {
                info.ArgumentList.Add(a);
            }

            info.Environment["windir"] = Path.Combine(temp, "Windows");
            info.Environment["SystemDrive"] = temp;
            info.Environment["ProgramData"] = Path.Combine(temp, "ProgramData");
            using (var p = Process.Start(info)!)
            {
                var err = p.StandardError.ReadToEnd();
                p.WaitForExit(60_000);
                Assert.True(p.ExitCode == 0, err);
            }

            var script = Path.Combine(temp, "WinForgeDeployment", SecurityFeatureHandler.Script);
            var bytes = File.ReadAllBytes(script);
            Assert.Equal([0xEF, 0xBB, 0xBF], bytes[..3]);
            var text = File.ReadAllText(script);
            var expected = result.Assets.Single(static a => a.RelativePath == SecurityFeatureHandler.Script).Content;
            Assert.Equal(expected.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n", "\r\n", StringComparison.Ordinal), text);
            Assert.True(File.Exists(Path.Combine(temp, "WinForgeDeployment", WallpaperFeatureHandler.Script)));
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    [Fact]
    public void Compile_WallpaperUrl_NoMediaFileAndScriptDownloads()
    {
        var project = new WinForgeProject
        {
            Personalization = new PersonalizationSettings
            {
                DesktopWallpaper = "https://example.com/img/fundo.PNG?x=1",
                LockScreenWallpaper = "https://example.com/bloqueio",
            },
        };

        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), project);

        Assert.Empty(result.MediaFiles);
        var script = Assert.Single(result.Assets, static a => a.RelativePath == WallpaperFeatureHandler.Script).Content;
        Assert.Contains("$desktopUrl = 'https://example.com/img/fundo.PNG?x=1'", script, StringComparison.Ordinal);
        Assert.Contains("$desktopFile = 'desktop.png'", script, StringComparison.Ordinal);
        Assert.Contains("$lockFile = 'lockscreen.jpg'", script, StringComparison.Ordinal);
        Assert.Contains("Get-WfImage", script, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("https://example.com/a.jpg", true)]
    [InlineData("http://example.com/a", true)]
    [InlineData("https://exa mple.com/a.jpg", false)]
    [InlineData("https://example.com/a'.jpg", false)]
    [InlineData("https://", false)]
    public void ValidateUrl_Cases(string url, bool ok) =>
        Assert.Equal(ok, WallpaperFiles.ValidateUrl(url) is null);

    [Fact]
    public void Validate_FtpIsNotUrl_TreatedAsFileAndRejected()
    {
        var report = ProjectValidator.Validate(new WinForgeProject { Personalization = new PersonalizationSettings { DesktopWallpaper = "ftp://x/y.gif" } });
        Assert.Contains(report.Issues, static i => i.Code == "personalization.wallpaper.format");
    }
}
