using System.Net;
using WinForge.Application.Updates;

namespace WinForge.Application.Tests.Updates;

public class UpdateCheckerTests
{
    private const string Release = """
        {"tag_name":"v1.0.3","html_url":"https://github.com/gabrielmaierbr/WinForge/releases/tag/v1.0.3","draft":false,"prerelease":false,
         "published_at":"2026-12-02T10:00:00Z","body":"Novidades",
         "assets":[{"browser_download_url":"https://github.com/gabrielmaierbr/WinForge/releases/download/v1.0.3/WinForge-1.0.3-win-x64.zip"}]}
        """;

    [Theory]
    [InlineData("v1.0.2", "1.0.2")]
    [InlineData("1.2", "1.2.0")]
    [InlineData("1.0.1+abc123", "1.0.1")]
    public void ParseTag_Formatos(string tag, string expected) => Assert.Equal(Version.Parse(expected), UpdateChecker.ParseTag(tag));

    [Fact]
    public void ParseTag_NaoVersao_Nulo() => Assert.Null(UpdateChecker.ParseTag("nightly"));

    [Fact]
    public void Parse_Release_LeVersaoELinks()
    {
        var info = UpdateChecker.Parse(Release)!;
        Assert.Equal(new Version(1, 0, 3), info.Version);
        Assert.EndsWith(".zip", info.DownloadUrl, StringComparison.Ordinal);
        Assert.StartsWith("https://github.com/", info.PageUrl, StringComparison.Ordinal);
    }

    [Fact]
    public void Parse_LinkForaDoGitHub_UsaPaginaPadrao()
    {
        var info = UpdateChecker.Parse(Release.Replace("https://github.com/gabrielmaierbr/WinForge/releases/tag/v1.0.3", "https://exemplo.com/x", StringComparison.Ordinal))!;
        Assert.Equal(UpdateChecker.ReleasesPage.ToString(), info.PageUrl);
    }

    [Fact]
    public void Parse_PreRelease_Ignora() =>
        Assert.Null(UpdateChecker.Parse(Release.Replace("\"prerelease\":false", "\"prerelease\":true", StringComparison.Ordinal)));

    [Fact]
    public async Task Check_VersaoMaisNova_Avisa()
    {
        using var http = new HttpClient(new Fixed(Release));
        var info = await new UpdateChecker(http).CheckAsync(new Version(1, 0, 2), CancellationToken.None);
        Assert.Equal("v1.0.3", info!.Tag);
    }

    [Fact]
    public async Task Check_MesmaVersao_Nulo()
    {
        using var http = new HttpClient(new Fixed(Release));
        Assert.Null(await new UpdateChecker(http).CheckAsync(new Version(1, 0, 3), CancellationToken.None));
    }

    [Fact]
    public void CurrentFrom_InformationalVersion() =>
        Assert.Equal(new Version(1, 0, 2), UpdateChecker.CurrentFrom("1.0.2+5045661abc"));

    private sealed class Fixed(string json) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) });
    }
}
