using WinForge.Windows.Installers;

namespace WinForge.Deployment.Tests.Windows;

public sealed class WingetDownloadArgumentsTests
{
    [Fact]
    public void Attempts_EndWithoutArchitectureOrScope()
    {
        Assert.Equal(("x64", "machine"), WingetDownloadService.Attempts[0]);
        Assert.Equal((null, null), WingetDownloadService.Attempts[^1]);
        Assert.Contains(WingetDownloadService.Attempts, static a => a.Architecture is null && a.Scope == "machine");
    }

    [Fact]
    public void NoApplicableInstaller_MatchesWingetHResult() =>
        Assert.Equal(-1978335216, WingetDownloadService.NoApplicableInstaller);

    [Theory]
    [InlineData(unchecked((int)0x8A150010), true)]
    [InlineData(unchecked((int)0x8A150104), true)]
    [InlineData(unchecked((int)0x8A150011), false)]
    [InlineData(1, false)]
    public void IsFilterMismatch_OnlyFilterErrors_RetryNext(int code, bool expected) =>
        Assert.Equal(expected, WingetDownloadService.IsFilterMismatch(code));

    [Fact]
    public void BuildArguments_WithoutFilters_NoArchitectureNorScope()
    {
        var args = WingetDownloadService.BuildArguments("Microsoft.VCRedist.2010.x86", @"C:\cache\vc", null, null);

        Assert.DoesNotContain("--architecture", args);
        Assert.DoesNotContain("--scope", args);
        Assert.Equal(["download", "--id", "Microsoft.VCRedist.2010.x86", "--exact", "--source", "winget"], args.Take(6));
        Assert.Equal("--disable-interactivity", args[^1]);
    }

    [Fact]
    public void BuildArguments_WithFilters_PassesBoth()
    {
        var args = WingetDownloadService.BuildArguments("Valve.Steam", @"C:\cache\steam", "x64", "machine").ToList();

        Assert.Equal("x64", args[args.IndexOf("--architecture") + 1]);
        Assert.Equal("machine", args[args.IndexOf("--scope") + 1]);
        Assert.Equal(@"C:\cache\steam", args[args.IndexOf("--download-directory") + 1]);
    }
}
