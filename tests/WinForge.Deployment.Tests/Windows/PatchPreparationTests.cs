using System.Text;
using WinForge.Core.Applications;
using WinForge.Windows.Installers;

namespace WinForge.Deployment.Tests.Windows;

public sealed class PatchPreparationTests
{
    [Theory]
    [InlineData(PatchPrepare.Discord)]
    [InlineData(PatchPrepare.Spicetify)]
    public void ScriptFor_Known_AsciiCrlfAndClosesByPid(string prepare)
    {
        var script = PatchPreparation.ScriptFor(prepare);

        Assert.Equal(script, Encoding.ASCII.GetString(Encoding.ASCII.GetBytes(script)));
        Assert.DoesNotContain("\n", script.Replace("\r\n", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.StartsWith("param([string]$Source)", script, StringComparison.Ordinal);
        Assert.Contains("Stop-Process -Id $p.Id", script, StringComparison.Ordinal);
        Assert.DoesNotContain("Stop-Process -Name", script, StringComparison.Ordinal);
    }

    [Fact]
    public void ScriptFor_Spicetify_InstallsCliInUserPathAndWaitsForPrefs()
    {
        var script = PatchPreparation.ScriptFor(PatchPrepare.Spicetify);

        Assert.Contains("Join-Path $env:LOCALAPPDATA 'spicetify'", script, StringComparison.Ordinal);
        Assert.Contains("SetEnvironmentVariable('Path', $newPath, 'User')", script, StringComparison.Ordinal);
        Assert.Contains(@"Spotify\prefs", script, StringComparison.Ordinal);
        Assert.Contains("Close-ByPid 'Spotify'", script, StringComparison.Ordinal);
    }

    [Fact]
    public void ScriptFor_Discord_RequiresInstallAndClosesDiscord()
    {
        var script = PatchPreparation.ScriptFor(PatchPrepare.Discord);

        Assert.Contains("'app-*'", script, StringComparison.Ordinal);
        Assert.Contains("Close-ByPid 'Discord'", script, StringComparison.Ordinal);
    }

    [Fact]
    public void ScriptFor_Unknown_Throws() =>
        Assert.Throws<InvalidOperationException>(() => PatchPreparation.ScriptFor("x"));
}
