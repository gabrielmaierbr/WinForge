using WinForge.Application.Maintenance;

namespace WinForge.Application.Tests.Maintenance;

public sealed class TempCleanupTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "wf-cleanup-" + Guid.NewGuid().ToString("N"));

    public TempCleanupTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private string Temp()
    {
        var temp = Path.Combine(_root, "Temp");
        Directory.CreateDirectory(Path.Combine(temp, "sub"));
        var old = DateTime.UtcNow.AddDays(-2);
        foreach (var name in new[] { "a.tmp", Path.Combine("sub", "b.log") })
        {
            var file = Path.Combine(temp, name);
            File.WriteAllText(file, "1234567890");
            File.SetLastWriteTimeUtc(file, old);
        }

        File.WriteAllText(Path.Combine(temp, "new.tmp"), "novo");
        return temp;
    }

    [Fact]
    public void Measure_SkipsRecentFiles()
    {
        var (bytes, files) = TempCleanup.Measure([Temp()], TimeSpan.FromHours(1), DateTime.UtcNow);

        Assert.Equal((20L, 2), (bytes, files));
    }

    [Fact]
    public void Execute_DeletesOldFilesAndEmptyFolders_KeepsRoot()
    {
        var temp = Temp();

        var result = TempCleanup.Execute([temp], TimeSpan.FromHours(1), DateTime.UtcNow);

        Assert.Equal((20L, 2, 0), (result.FreedBytes, result.Deleted, result.Skipped));
        Assert.True(Directory.Exists(temp));
        Assert.False(Directory.Exists(Path.Combine(temp, "sub")));
        Assert.True(File.Exists(Path.Combine(temp, "new.tmp")));
    }

    [Fact]
    public void Execute_FolderNotNamedTemp_Ignored()
    {
        var other = Path.Combine(_root, "Documentos");
        Directory.CreateDirectory(other);
        var file = Path.Combine(other, "x.txt");
        File.WriteAllText(file, "x");
        File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddDays(-5));

        var result = TempCleanup.Execute([other], TimeSpan.Zero, DateTime.UtcNow);

        Assert.Equal(0, result.Deleted);
        Assert.True(File.Exists(file));
    }
}
