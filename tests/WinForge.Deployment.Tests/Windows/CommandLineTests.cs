using WinForge.Windows.Processes;

namespace WinForge.Deployment.Tests.Windows;

public class CommandLineTests
{
    [Theory]
    [InlineData("/silent", "/silent")]
    [InlineData("", @"""""")]
    [InlineData(@"C:\Pasta com espaço\a.exe", @"""C:\Pasta com espaço\a.exe""")]
    [InlineData(@"a""b", @"""a\""b""")]
    [InlineData(@"C:\fim\ com\", @"""C:\fim\ com\\""")]
    public void Quote_FollowsWindowsRules(string input, string expected)
    {
        Assert.Equal(expected, CommandLine.Quote(input));
    }

    [Fact]
    public void Build_QuotesFileAndEachArgument()
    {
        Assert.Equal(@"""C:\a b\x.exe"" /silent ""x y""", CommandLine.Build(@"C:\a b\x.exe", ["/silent", "x y"]));
    }
}
