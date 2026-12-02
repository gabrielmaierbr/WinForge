using WinForge.Windows.Network;

namespace WinForge.Deployment.Tests.Windows;

public class WindowsUpdateParseTests
{
    [Fact]
    public void Parse_ListaKbEReinicio()
    {
        var scan = WindowsUpdateService.Parse("""{"updates":[{"title":"Atualização cumulativa","kb":"5050001","downloaded":true,"size":1048576}],"reboot":true,"lastInstall":"2026-11-20T00:00:00.0000000"}""");

        var u = Assert.Single(scan.Updates);
        Assert.Equal("KB5050001", u.Kb);
        Assert.True(u.Downloaded);
        Assert.True(scan.RebootRequired);
        Assert.NotNull(scan.LastInstall);
    }

    [Fact]
    public void Parse_SemAtualizacoes_ListaVazia()
    {
        var scan = WindowsUpdateService.Parse("""{"updates":[],"reboot":false,"lastInstall":null}""");
        Assert.Empty(scan.Updates);
        Assert.Null(scan.LastInstall);
    }
}
