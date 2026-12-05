using WinForge.Windows.Installers;

namespace WinForge.Deployment.Tests.Windows;

public sealed class PortableInstallerTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "WinForgeTests", Guid.NewGuid().ToString("N"));

    [Theory]
    [InlineData("Gaming Services Repair Tool 1.2.3", "Gaming Services Repair Tool")]
    [InlineData("Gaming Services Repair Tool v10.0.1", "Gaming Services Repair Tool")]
    [InlineData("LocalSend", "LocalSend")]
    public void DisplayName_TrailingVersion_Removed(string name, string expected) =>
        Assert.Equal(expected, PortableInstaller.DisplayName(name));

    [Fact]
    public void Install_TempFolders_CopiesAndCreatesShortcut()
    {
        var source = Path.Combine(_dir, "pkg");
        Directory.CreateDirectory(source);
        var exe = Path.Combine(source, "GamingRepairTool.exe");
        File.WriteAllText(exe, "x");
        var programFiles = Path.Combine(_dir, "pf");
        var programs = Path.Combine(_dir, "desktop");

        var code = PortableInstaller.Install(exe, "Gaming Services Repair Tool 1.0", programFiles, programs);

        Assert.Equal(0, code);
        Assert.True(File.Exists(Path.Combine(programFiles, PortableInstaller.ToolsFolder, "Gaming Services Repair Tool", "GamingRepairTool.exe")));
        Assert.True(File.Exists(Path.Combine(programs, "Gaming Services Repair Tool.lnk")));
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }
}
