using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;

namespace WinForge.Application.Updates;

/// <summary>Versão publicada mais nova que a instalada.</summary>
/// <param name="DownloadSha256">SHA-256 do zip (campo "digest" do GitHub ou linha "SHA-256" das notas).</param>
public sealed record UpdateInfo(Version Version, string Tag, string PageUrl, string? DownloadUrl, string? Notes, DateTime? PublishedUtc,
    string? DownloadSha256 = null, long? DownloadSize = null);

/// <summary>
/// Consulta a última versão publicada nos Releases do GitHub (API pública, sem login e sem enviar dados
/// do computador). Só avisa: baixar e instalar continua sendo decisão do usuário.
/// </summary>
public sealed partial class UpdateChecker(HttpClient http)
{
    public const string Repository = "gabrielmaierbr/WinForge";

    public static Uri LatestApi { get; } = new($"https://api.github.com/repos/{Repository}/releases/latest");

    public static Uri ReleasesPage { get; } = new($"https://github.com/{Repository}/releases");

    /// <summary>Devolve a atualização se houver versão mais nova; nulo se já estiver na mais recente.</summary>
    /// <exception cref="HttpRequestException">Sem internet, repositório indisponível ou limite da API.</exception>
    public async Task<UpdateInfo?> CheckAsync(Version current, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(current);
        using var request = new HttpRequestMessage(HttpMethod.Get, LatestApi);
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue("WinForge-Studio", current.ToString(3)));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        using var response = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var latest = Parse(json);
        return latest is not null && latest.Version > Normalize(current) ? latest : null;
    }

    public static UpdateInfo? Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.TryGetProperty("draft", out var draft) && draft.ValueKind == JsonValueKind.True
            || root.TryGetProperty("prerelease", out var pre) && pre.ValueKind == JsonValueKind.True)
        {
            return null;
        }

        var tag = root.TryGetProperty("tag_name", out var t) ? t.GetString() : null;
        if (tag is null || ParseTag(tag) is not { } version)
        {
            return null;
        }

        string? download = null;
        string? digest = null;
        long? size = null;
        if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
        {
            foreach (var asset in assets.EnumerateArray())
            {
                var url = asset.TryGetProperty("browser_download_url", out var u) ? u.GetString() : null;
                if (url is null || !url.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                download = url;
                if (asset.TryGetProperty("digest", out var d) && d.GetString() is { } dv && dv.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
                {
                    digest = dv[7..];
                }

                size = asset.TryGetProperty("size", out var sz) && sz.ValueKind == JsonValueKind.Number ? sz.GetInt64() : null;
                break;
            }
        }

        var page = root.TryGetProperty("html_url", out var h) ? h.GetString() : null;
        DateTime? published = root.TryGetProperty("published_at", out var p) && p.ValueKind == JsonValueKind.String
            && DateTime.TryParse(p.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dt) ? dt : null;
        var notes = root.TryGetProperty("body", out var b) && b.ValueKind == JsonValueKind.String ? b.GetString() : null;
        digest ??= notes is null ? null : ShaInNotes().Match(notes) is { Success: true } m ? m.Groups[1].Value : null;

        // Só links do próprio GitHub (evita abrir endereço inesperado vindo da resposta).
        return new UpdateInfo(version, tag, IsGitHub(page) ? page! : ReleasesPage.ToString(), IsGitHub(download) ? download : null, notes, published,
            digest is { Length: 64 } && digest.All(Uri.IsHexDigit) ? digest.ToUpperInvariant() : null, size);
    }

    /// <summary>"v1.2.3" ou "1.2.3" → 1.2.3; nulo se não for uma versão.</summary>
    public static Version? ParseTag(string tag)
    {
        ArgumentNullException.ThrowIfNull(tag);
        var text = tag.Trim().TrimStart('v', 'V');
        var plus = text.IndexOfAny(['+', '-']);
        if (plus > 0)
        {
            text = text[..plus];
        }

        return Version.TryParse(text, out var v) ? Normalize(v) : null;
    }

    /// <summary>Versão do aplicativo a partir do InformationalVersion ("1.0.2+abc123").</summary>
    public static Version CurrentFrom(string? informationalVersion) =>
        informationalVersion is not null && ParseTag(informationalVersion) is { } v ? v : new Version(0, 0, 0);

    [System.Text.RegularExpressions.GeneratedRegex(@"SHA-256[^`]*`([0-9A-Fa-f]{64})`", System.Text.RegularExpressions.RegexOptions.CultureInvariant)]
    private static partial System.Text.RegularExpressions.Regex ShaInNotes();

    private static Version Normalize(Version v) => new(v.Major, v.Minor, Math.Max(v.Build, 0));

    private static bool IsGitHub(string? url) =>
        url is not null && Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps
        && (u.Host == "github.com" || u.Host.EndsWith(".github.com", StringComparison.OrdinalIgnoreCase) || u.Host == "objects.githubusercontent.com");
}
