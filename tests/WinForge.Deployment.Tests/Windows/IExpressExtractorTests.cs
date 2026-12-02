using WinForge.Windows.Installers;

namespace WinForge.Deployment.Tests.Windows;

public class IExpressExtractorTests
{
    [Fact]
    public void ReadCabinet_RegularExecutable_ReturnsNull()
    {
        var explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");

        Assert.Null(IExpressExtractor.ReadCabinet(explorer));
    }

    [Fact]
    public async Task ExtractAsync_NotIExpress_Throws()
    {
        var explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        var target = Path.Combine(Path.GetTempPath(), "winforge-iexpress-" + Guid.NewGuid().ToString("N"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => IExpressExtractor.ExtractAsync(explorer, target, CancellationToken.None));
        Assert.False(Directory.Exists(target));
    }
}
