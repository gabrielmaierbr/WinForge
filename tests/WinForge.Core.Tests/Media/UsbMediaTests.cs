using WinForge.Core.Media;

namespace WinForge.Core.Tests.Media;

public class UsbMediaTests
{
    private const long Gb = 1_000_000_000;

    private static UsbDisk Disk(long size, params string[] letters) => new(2, "SanDisk Ultra", size, letters);

    [Fact]
    public void Problem_IsoFits_IsNull() =>
        Assert.Null(UsbMedia.Problem(Disk(16 * Gb, "E:"), 7 * Gb, @"D:\ISOs\Win11 WinForge.iso"));

    [Fact]
    public void Problem_DiskSmallerThan8Gb_Explains() =>
        Assert.Contains("8 GB", UsbMedia.Problem(Disk(4 * Gb), 3 * Gb, null), StringComparison.Ordinal);

    [Fact]
    public void Problem_IsoLargerThanDisk_ShowsBothSizes()
    {
        var problem = UsbMedia.Problem(Disk(8 * Gb), 9 * Gb, null);
        Assert.NotNull(problem);
        Assert.Contains("A ISO precisa de", problem, StringComparison.Ordinal);
    }

    [Fact]
    public void Problem_IsoLargerThanFat32Partition_ConsidersOnly32Gb() =>
        Assert.NotNull(UsbMedia.Problem(Disk(128 * Gb), 34 * Gb, null));

    [Fact]
    public void Problem_IsoOnSameUsb_Blocks() =>
        Assert.Contains("neste pendrive", UsbMedia.Problem(Disk(32 * Gb, "E:"), 7 * Gb, @"e:\win.iso"), StringComparison.Ordinal);

    [Fact]
    public void Problem_SourceIsoOnSameUsb_Blocks() =>
        Assert.Contains("ISO de origem", UsbMedia.Problem(Disk(32 * Gb, "F:"), 7 * Gb, @"D:\out\WinForge.iso", @"f:\Win11.iso"), StringComparison.Ordinal);

    [Fact]
    public void Problem_SourceIsoOnOtherDisk_IsNull() =>
        Assert.Null(UsbMedia.Problem(Disk(32 * Gb, "F:"), 7 * Gb, @"D:\out\WinForge.iso", @"C:\ISOs\Win11.iso"));

    [Fact]
    public void PartitionBytes_LargeDisk_CapsAtFat32Limit()
    {
        Assert.Equal(UsbMedia.MaxFat32PartitionBytes, UsbMedia.PartitionBytes(256 * Gb));
        Assert.Equal(16 * Gb, UsbMedia.PartitionBytes(16 * Gb));
    }

    [Fact]
    public void SplitPart_IsBelowFat32FileLimit() =>
        Assert.True(UsbMedia.SplitPartMegabytes * 1024L * 1024 < UsbMedia.MaxFat32FileBytes);

    [Fact]
    public void ParseDisks_SingleObjectAndList_ReadsAll()
    {
        var one = UsbMedia.ParseDisks("""{"number":3,"name":"Kingston DataTraveler","size":15518924800,"letters":["F:"]}""");
        Assert.Equal(3, Assert.Single(one).Number);

        var many = UsbMedia.ParseDisks("""[{"number":4,"name":"B","size":8000000000,"letters":[]},{"number":2,"name":"A","size":32000000000,"letters":["G:","E:"]}]""");
        Assert.Equal([2, 4], many.Select(static d => d.Number));
        Assert.Equal(["E:", "G:"], many[0].Letters);
    }

    [Fact]
    public void ParseDisks_InvalidEntries_AreSkipped()
    {
        Assert.Empty(UsbMedia.ParseDisks(""));
        Assert.Empty(UsbMedia.ParseDisks("""[{"number":-1,"size":100},{"number":2,"size":0},{"name":"x"}]"""));
    }

    [Fact]
    public void ParseStatus_Running_ReadsStageAndLetter()
    {
        var s = UsbMedia.ParseStatus("\uFEFF" + """{"stage":"makingbootable","letter":"E:","finished":false,"ok":false,"message":null}""");
        Assert.NotNull(s);
        Assert.Equal(UsbWriteStage.MakingBootable, s.Stage);
        Assert.Equal("E:", s.Letter);
        Assert.False(s.Finished);
    }

    [Fact]
    public void ParseStatus_Failed_KeepsMessage()
    {
        var s = UsbMedia.ParseStatus("""{"stage":"formatting","letter":null,"finished":true,"ok":false,"message":"Acesso negado"}""");
        Assert.NotNull(s);
        Assert.True(s.Finished);
        Assert.False(s.Succeeded);
        Assert.Equal("Acesso negado", s.Message);
    }

    [Fact]
    public void ParseStatus_PartialFile_IsNull() =>
        Assert.Null(UsbMedia.ParseStatus("""{"stage":"cop"""));

    [Fact]
    public void Label_WithLetters_ShowsNameLettersAndSize() =>
        Assert.StartsWith("SanDisk Ultra (E:) · ", Disk(16 * Gb, "E:").Label, StringComparison.Ordinal);
}
