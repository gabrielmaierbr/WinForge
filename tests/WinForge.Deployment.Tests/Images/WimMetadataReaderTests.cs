using WinForge.Core.Project;
using WinForge.Deployment.Images;
using WinForge.Deployment.Tests.Fixtures;

namespace WinForge.Deployment.Tests.Images;

public class WimMetadataReaderTests
{
    [Fact]
    public async Task ReadAsync_SyntheticWim_ReturnsEditionsOrderedByIndex()
    {
        using var stream = new MemoryStream(SyntheticWim.Build(SyntheticWim.TwoEditionsXml));

        var editions = await WimMetadataReader.ReadAsync(stream, CancellationToken.None);

        Assert.Equal([1, 2], editions.Select(static e => e.Index));
        var pro = editions[1];
        Assert.Equal("Professional", pro.EditionId);
        Assert.Equal(TargetArchitecture.Amd64, pro.Architecture);
        Assert.Equal(26300, pro.Build);
        Assert.Equal("26300.9457", pro.FullBuild);
        Assert.True(pro.IsWindows11);
        Assert.Equal(["pt-BR"], pro.Languages);
        Assert.Equal(20000000000, pro.TotalBytes);
    }

    [Fact]
    public async Task ReadAsync_Build19045_IsNotWindows11()
    {
        using var stream = new MemoryStream(SyntheticWim.Build(SyntheticWim.TwoEditionsXml));

        var home = (await WimMetadataReader.ReadAsync(stream, CancellationToken.None))[0];

        Assert.False(home.IsWindows11);
        Assert.Equal(TargetArchitecture.Arm64, home.Architecture);
        Assert.Equal(["en-US", "pt-BR"], home.Languages);
        Assert.Equal("en-US", home.DefaultLanguage);
        Assert.Equal("Windows 10 Home", home.Label);
    }

    [Fact]
    public async Task ReadAsync_WrongMagic_Throws()
    {
        using var stream = new MemoryStream(SyntheticWim.Build(SyntheticWim.TwoEditionsXml, validMagic: false));

        await Assert.ThrowsAsync<WimFormatException>(() => WimMetadataReader.ReadAsync(stream, CancellationToken.None));
    }

    [Fact]
    public async Task ReadAsync_XmlSizeBeyondFile_Throws()
    {
        using var stream = new MemoryStream(SyntheticWim.Build(SyntheticWim.TwoEditionsXml, overrideXmlSize: 10_000_000));

        await Assert.ThrowsAsync<WimFormatException>(() => WimMetadataReader.ReadAsync(stream, CancellationToken.None));
    }

    [Fact]
    public void Parse_Dtd_IsRejected()
    {
        const string xml = """<!DOCTYPE WIM [<!ENTITY x "y">]><WIM><IMAGE INDEX="1"><NAME>&x;</NAME></IMAGE></WIM>""";

        Assert.Throws<WimFormatException>(() => WimMetadataReader.Parse(xml));
    }

    [Fact]
    public void Parse_UnknownArchitecture_IsNull()
    {
        var editions = WimMetadataReader.Parse("""<WIM><IMAGE INDEX="1"><NAME>x</NAME><WINDOWS><ARCH>0</ARCH></WINDOWS></IMAGE></WIM>""");

        Assert.Null(Assert.Single(editions).Architecture);
    }
}
