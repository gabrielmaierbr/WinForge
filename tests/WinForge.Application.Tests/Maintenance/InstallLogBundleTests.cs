using System.IO.Compression;
using WinForge.Application.Maintenance;

namespace WinForge.Application.Tests.Maintenance;

public sealed class InstallLogBundleTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "WinForgeTests", Guid.NewGuid().ToString("N"));

    private string Touch(string relative, string content)
    {
        var p = Path.Combine(_dir, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        File.WriteAllText(p, content);
        return p;
    }

    [Fact]
    public void Redact_ProductKeyAndPassword_Masked()
    {
        var text = InstallLogBundle.Redact("key ABCDE-12345-FGHIJ-67890-KLMNO\n<Password><Value>segredo</Value>\npassword=abc123\n");

        Assert.DoesNotContain("ABCDE-12345", text, StringComparison.Ordinal);
        Assert.DoesNotContain("segredo", text, StringComparison.Ordinal);
        Assert.DoesNotContain("abc123", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(@"C:\Windows\Panther\unattend.xml", true)]
    [InlineData(@"C:\Windows\Panther\unattend-original.xml", true)]
    [InlineData(@"C:\ProgramData\WinForge\Logs\x.xml", true)]
    [InlineData(@"C:\Windows\Panther\setupact.log", false)]
    public void IsExcluded_AnswerFilesAndXml_Excluded(string path, bool expected) =>
        Assert.Equal(expected, InstallLogBundle.IsExcluded(path));

    [Fact]
    public async Task CreateAsync_PantherAndWinForgeLogs_ZipWithSummaryWithoutAnswerFile()
    {
        var windows = Path.Combine(_dir, "Windows");
        var programData = Path.Combine(_dir, "ProgramData");
        var deployment = Path.Combine(_dir, "WinForgeDeployment");
        Touch(@"Windows\Panther\setupact.log", "ok");
        Touch(@"Windows\Panther\setuperr.log", "erro 1\nerro 2\n");
        Touch(@"Windows\Panther\unattend.xml", "<Password>x</Password>");
        Touch(@"ProgramData\WinForge\Logs\NetFx3.log", "DISM terminou com codigo 0");
        Touch(@"WinForgeDeployment\State\state.json", "{}");
        var sources = InstallLogBundle.Sources(windows, programData, deployment);
        var zipPath = Path.Combine(_dir, "diag.zip");

        var summary = await InstallLogBundle.CreateAsync(zipPath, sources, "teste", CancellationToken.None);

        Assert.Equal(2, summary.SetupErrorLines);
        using var zip = ZipFile.OpenRead(zipPath);
        var names = zip.Entries.Select(static e => e.FullName).ToList();
        Assert.Contains("Panther/setuperr.log", names);
        Assert.Contains("WinForge/Logs/NetFx3.log", names);
        Assert.Contains("WinForgeDeployment/State/state.json", names);
        Assert.Contains("resumo.txt", names);
        Assert.DoesNotContain(names, static n => n.Contains("unattend", StringComparison.OrdinalIgnoreCase));
        Assert.Equal((4, 2), InstallLogBundle.Peek(sources));
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }
}
