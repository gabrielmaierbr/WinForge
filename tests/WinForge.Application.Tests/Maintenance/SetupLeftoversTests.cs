using WinForge.Application.Maintenance;

namespace WinForge.Application.Tests.Maintenance;

public sealed class SetupLeftoversTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "wf-leftovers-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public void Find_OnlyExistingAnswerFiles_WithSizes()
    {
        var windows = Path.Combine(_root, "Windows");
        Directory.CreateDirectory(Path.Combine(windows, "Panther"));
        File.WriteAllText(Path.Combine(windows, "Panther", "unattend.xml"), "12345");
        File.WriteAllText(Path.Combine(windows, "Panther", "setupact.log"), "log");
        Directory.CreateDirectory(Path.Combine(windows, "Setup", "Scripts"));
        File.WriteAllText(Path.Combine(windows, "Setup", "Scripts", "a.ps1"), "123");

        var found = SetupLeftovers.Find(SetupLeftovers.AnswerFileCandidates(windows));

        Assert.Equal(2, found.Count);
        Assert.Contains(found, static f => f.Path.EndsWith("unattend.xml", StringComparison.Ordinal) && f.Bytes == 5 && !f.IsFolder);
        Assert.Contains(found, static f => f.IsFolder && f.Bytes == 3);
        Assert.DoesNotContain(found, static f => f.Path.EndsWith(".log", StringComparison.Ordinal));
    }

    [Fact]
    public void PreviousWindows_SystemDrive_PointsToWindowsOld()
    {
        Assert.Equal(@"C:\Windows.old", SetupLeftovers.PreviousWindows("C:"));
        Assert.Equal(@"C:\Windows.old", SetupLeftovers.PreviousWindows(@"C:\"));
    }
}
