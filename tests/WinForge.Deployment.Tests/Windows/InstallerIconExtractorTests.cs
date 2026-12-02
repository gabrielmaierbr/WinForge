using WinForge.Windows.Installers;

namespace WinForge.Deployment.Tests.Windows;

public class InstallerIconExtractorTests
{
    [Fact]
    public void BuildIco_GroupWithTwoImages_WritesHeaderAndOffsets()
    {
        byte[] group =
        [
            0, 0, 1, 0, 2, 0,
            16, 16, 0, 0, 1, 0, 32, 0, 3, 0, 0, 0, 1, 0,
            32, 32, 0, 0, 1, 0, 32, 0, 2, 0, 0, 0, 2, 0,
        ];
        var images = new Dictionary<ushort, byte[]> { [1] = [9, 9, 9], [2] = [7, 7] };

        var ico = InstallerIconExtractor.BuildIco(group, id => images.GetValueOrDefault(id));

        Assert.NotNull(ico);
        Assert.Equal([0, 0, 1, 0, 2, 0], ico[..6]);
        Assert.Equal(16, ico[6]);
        Assert.Equal(38u, BitConverter.ToUInt32(ico, 6 + 12));
        Assert.Equal(41u, BitConverter.ToUInt32(ico, 22 + 12));
        Assert.Equal([9, 9, 9, 7, 7], ico[38..]);
    }

    [Fact]
    public void BuildIco_MissingImages_ReturnsNull()
    {
        byte[] group = [0, 0, 1, 0, 1, 0, 16, 16, 0, 0, 1, 0, 32, 0, 3, 0, 0, 0, 5, 0];

        Assert.Null(InstallerIconExtractor.BuildIco(group, _ => null));
    }

    [Fact]
    public void TryExtract_SystemExecutable_ReturnsIcoFile()
    {
        var explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");

        var ico = InstallerIconExtractor.TryExtract(explorer);

        Assert.NotNull(ico);
        Assert.Equal([0, 0, 1, 0], ico[..4]);
        Assert.True(BitConverter.ToUInt16(ico, 4) > 0);
    }

    [Fact]
    public void TryExtract_MissingOrUnknownFile_ReturnsNull()
    {
        var text = Path.GetTempFileName();
        try
        {
            Assert.Null(InstallerIconExtractor.TryExtract(text));
            Assert.Null(InstallerIconExtractor.TryExtract(text + ".exe"));
        }
        finally
        {
            File.Delete(text);
        }
    }
}
