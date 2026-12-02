using WinForge.Core.Contracts;
using WinForge.Deployment.Iso;
using WinForge.Deployment.Tests.Fixtures;

namespace WinForge.Deployment.Tests.Iso;

public sealed class IsoInspectorTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "WinForgeTests", Guid.NewGuid().ToString("N"));

    /// <summary>Simula montagem apontando para uma pasta que imita a mídia.</summary>
    private sealed class FakeMounter(string root, bool mountedByUs) : IIsoMounter
    {
        public int Dismounts { get; private set; }

        public Task<MountedIso> MountReadOnlyAsync(string imagePath, CancellationToken cancellationToken) =>
            Task.FromResult(new MountedIso(imagePath, root, mountedByUs));

        public Task DismountAsync(MountedIso mounted, CancellationToken cancellationToken)
        {
            if (mounted.MountedByWinForge)
            {
                Dismounts++;
            }

            return Task.CompletedTask;
        }
    }

    private (string Iso, string Root) CreateMedia(string wimXml)
    {
        var root = Path.Combine(_dir, "media");
        foreach (var f in new[] { "setup.exe", @"sources\boot.wim", @"boot\etfsboot.com", @"efi\microsoft\boot\efisys.bin" })
        {
            var p = Path.Combine(root, f);
            Directory.CreateDirectory(Path.GetDirectoryName(p)!);
            File.WriteAllBytes(p, [0]);
        }

        File.WriteAllBytes(Path.Combine(root, "sources", "install.wim"), SyntheticWim.Build(wimXml));
        var iso = Path.Combine(_dir, "origem.iso");
        File.WriteAllBytes(iso, [1, 2, 3]);
        return (iso, root);
    }

    [Fact]
    public async Task InspectAsync_ValidMedia_ReturnsEditionsAndDismounts()
    {
        var (iso, root) = CreateMedia(SyntheticWim.TwoEditionsXml);
        var mounter = new FakeMounter(root, mountedByUs: true);
        var before = File.ReadAllBytes(iso);

        var result = await new IsoInspector(mounter).InspectAsync(iso, CancellationToken.None);

        Assert.Equal(2, result.Editions.Count);
        Assert.Equal(["en-US", "pt-BR"], result.AllLanguages);
        Assert.True(result.Layout.IsUsable);
        Assert.Equal(1, mounter.Dismounts);
        Assert.Equal(before, File.ReadAllBytes(iso));
    }

    [Fact]
    public async Task InspectAsync_AlreadyMountedByUser_DoesNotDismount()
    {
        var (iso, root) = CreateMedia(SyntheticWim.TwoEditionsXml);
        var mounter = new FakeMounter(root, mountedByUs: false);

        await new IsoInspector(mounter).InspectAsync(iso, CancellationToken.None);

        Assert.Equal(0, mounter.Dismounts);
    }

    [Fact]
    public async Task InspectAsync_OnlyWindows10_WarnsNotWindows11()
    {
        const string win10 = """<WIM><IMAGE INDEX="1"><NAME>Windows 10 Pro</NAME><WINDOWS><ARCH>9</ARCH><VERSION><MAJOR>10</MAJOR><BUILD>19045</BUILD></VERSION></WINDOWS></IMAGE></WIM>""";
        var (iso, root) = CreateMedia(win10);

        var result = await new IsoInspector(new FakeMounter(root, true)).InspectAsync(iso, CancellationToken.None);

        Assert.Contains(result.Layout.Issues, static i => i.Code == "media.notWindows11");
    }

    [Fact]
    public async Task InspectAsync_CorruptWim_ReportsErrorAndStillDismounts()
    {
        var (iso, root) = CreateMedia(SyntheticWim.TwoEditionsXml);
        File.WriteAllBytes(Path.Combine(root, "sources", "install.wim"), new byte[300]);
        var mounter = new FakeMounter(root, true);

        var result = await new IsoInspector(mounter).InspectAsync(iso, CancellationToken.None);

        Assert.False(result.Layout.IsUsable);
        Assert.Contains(result.Layout.Issues, static i => i.Code == "media.metadataUnreadable");
        Assert.Equal(1, mounter.Dismounts);
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }
}
