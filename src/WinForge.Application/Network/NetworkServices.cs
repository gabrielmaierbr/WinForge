using System.Text;
using System.Text.Json;
using WinForge.Application.Deployment;
using WinForge.Core.Network;

namespace WinForge.Application.Network;

/// <summary>Lê os adaptadores e altera somente o DNS IPv4 de um adaptador (nunca IP, rotas ou IPv6).</summary>
public interface INetworkConfigurator
{
    Task<IReadOnlyList<NetworkAdapterInfo>> ReadAsync(CancellationToken cancellationToken);

    /// <summary><paramref name="servers"/> nulo = voltar ao automático (DHCP).</summary>
    Task SetDnsAsync(int interfaceIndex, IReadOnlyList<string>? servers, CancellationToken cancellationToken);

    /// <summary><paramref name="config"/> nulo = IP automático (DHCP).</summary>
    Task SetIpv4Async(int interfaceIndex, Ipv4Static? config, CancellationToken cancellationToken);
}

public sealed record DomainJoinResult(bool Succeeded, int ErrorCode, string Message);

/// <summary>Ingressa o computador num domínio existente. Credencial só em memória; nunca gravada nem registrada em log.</summary>
public interface IDomainJoiner
{
    /// <param name="withNewName">O nome do computador foi trocado nesta sessão (ainda sem reiniciar).</param>
    Task<DomainJoinResult> JoinAsync(string domain, string account, string password, bool withNewName, CancellationToken cancellationToken);
}

/// <summary>Leitura do JSON do script de rede e o arquivo do DNS anterior (para desfazer).</summary>
public static class NetworkJson
{
    public static IReadOnlyList<NetworkAdapterInfo> ParseAdapters(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement.ValueKind == JsonValueKind.Array ? doc.RootElement : default;
        var list = new List<NetworkAdapterInfo>();
        if (root.ValueKind != JsonValueKind.Array)
        {
            return list;
        }

        foreach (var a in root.EnumerateArray())
        {
            if (!a.TryGetProperty("index", out var idx) || idx.ValueKind != JsonValueKind.Number)
            {
                continue;
            }

            var dns = a.TryGetProperty("dns", out var d) && d.ValueKind == JsonValueKind.Array
                ? d.EnumerateArray().Select(static x => x.GetString()).OfType<string>().Where(Ipv4Text.IsValidAddress).ToList()
                : [];
            int? prefix = a.TryGetProperty("prefix", out var p) && p.ValueKind == JsonValueKind.Number ? p.GetInt32() : null;
            list.Add(new NetworkAdapterInfo(
                idx.GetInt32(),
                Text(a, "alias") ?? "?",
                Text(a, "description") ?? string.Empty,
                Bool(a, "dhcp"),
                Text(a, "ipv4"),
                prefix,
                Text(a, "gateway") is { Length: > 0 } gw ? gw : null,
                dns,
                Bool(a, "dnsStatic")));
        }

        return list;
    }

    public static async Task SaveSnapshotAsync(string path, DnsSnapshot snapshot, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, DeploymentJson.Serialize(snapshot), new UTF8Encoding(false), cancellationToken).ConfigureAwait(false);
    }

    public static async Task SaveIpSnapshotAsync(string path, IpSnapshot snapshot, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, DeploymentJson.Serialize(snapshot), new UTF8Encoding(false), cancellationToken).ConfigureAwait(false);
    }

    public static async Task<IpSnapshot?> LoadIpSnapshotAsync(string path, CancellationToken cancellationToken) =>
        File.Exists(path)
            ? JsonSerializer.Deserialize<IpSnapshot>(await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false), DeploymentJson.Options)
            : null;

    public static async Task<DnsSnapshot?> LoadSnapshotAsync(string path, CancellationToken cancellationToken) =>
        File.Exists(path)
            ? JsonSerializer.Deserialize<DnsSnapshot>(await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false), DeploymentJson.Options)
            : null;

    private static string? Text(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static bool Bool(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;
}
