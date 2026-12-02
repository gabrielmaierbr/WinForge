using WinForge.Application.Network;
using WinForge.Core.Network;

namespace WinForge.Application.Tests.Network;

public class NetworkJsonTests
{
    [Fact]
    public void ParseAdapters_SaidaDoScript_MontaAdaptador()
    {
        const string json = """
            [{"index":9,"alias":"Ethernet","description":"Intel(R) I211","dhcp":true,"ipv4":"192.168.1.17","prefix":24,
              "gateway":"192.168.1.1","dns":["8.8.8.8","1.1.1.1","fe80::1"],"dnsStatic":false}]
            """;

        var a = Assert.Single(NetworkJson.ParseAdapters(json));

        Assert.Equal(9, a.InterfaceIndex);
        Assert.Equal("255.255.255.0", a.Mask);
        Assert.Equal("192.168.1.1", a.Gateway);
        Assert.Equal(["8.8.8.8", "1.1.1.1"], a.DnsServers);
        Assert.True(a.Dhcp);
        Assert.False(a.DnsIsStatic);
    }

    [Fact]
    public void ParseAdapters_SemGatewayEIp_CamposNulos()
    {
        var a = Assert.Single(NetworkJson.ParseAdapters("""[{"index":3,"alias":"Wi-Fi","description":"x","dhcp":false,"ipv4":null,"prefix":null,"gateway":null,"dns":[],"dnsStatic":true}]"""));
        Assert.Null(a.Ipv4);
        Assert.Null(a.Mask);
        Assert.Null(a.Gateway);
    }

    [Fact]
    public async Task Snapshot_SalvaELe()
    {
        var path = Path.Combine(Path.GetTempPath(), "wf-dns-" + Guid.NewGuid().ToString("N"), "dns-snapshot.json");
        try
        {
            var snapshot = new DnsSnapshot(9, "Ethernet", ["192.168.0.10"], true, new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc));
            await NetworkJson.SaveSnapshotAsync(path, snapshot, CancellationToken.None);
            var read = await NetworkJson.LoadSnapshotAsync(path, CancellationToken.None);
            Assert.Equal(snapshot.Servers, read!.Servers);
            Assert.True(read.WasStatic);
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(path)!, recursive: true);
        }
    }
}
