using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace WinForge.Studio.Services;

/// <summary>
/// Ícone do site do programa (favicon público), só para exibição no Studio. Cada endereço é baixado
/// uma única vez e guardado em <c>%LocalAppData%\WinForge\Library\_icons\web\</c>; depois disso não há
/// mais requisições. Sem internet ou sem resposta válida, o card usa o ícone do instalador ou da categoria.
/// Nada daqui vai para a ISO nem para o Setup Center.
/// </summary>
public static class WebIconService
{
    private const int MaxBytes = 256 * 1024;
    private static readonly SemaphoreSlim Gate = new(4);
    private static readonly HttpClient Http = CreateClient();

    public static string Folder { get; } = Path.Combine(LibraryIconService.IconFolder, "web");

    public static async Task<ImageSource?> LoadAsync(string url, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);
        var cached = Path.Combine(Folder, CacheName(url));
        try
        {
            if (!File.Exists(cached))
            {
                var bytes = await DownloadAsync(url, cancellationToken).ConfigureAwait(false);
                if (bytes is null || Decode(bytes) is null)
                {
                    return null;
                }

                Directory.CreateDirectory(Folder);
                await File.WriteAllBytesAsync(cached, bytes, cancellationToken).ConfigureAwait(false);
            }

            return Decode(await File.ReadAllBytesAsync(cached, cancellationToken).ConfigureAwait(false));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or HttpRequestException or TaskCanceledException)
        {
            return null;
        }
    }

    /// <summary>Nome do arquivo em cache: hash do endereço (muda o endereço, baixa de novo).</summary>
    public static string CacheName(string url) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(url)))[..24].ToLowerInvariant() + ".img";

    private static async Task<byte[]?> DownloadAsync(string url, CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            return null;
        }

        await Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            // Os serviços devolvem 404 com um globo genérico quando não conhecem o site: tratado como "sem ícone".
            using var response = await Http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode
                || response.Content.Headers.ContentType?.MediaType?.StartsWith("image/", StringComparison.OrdinalIgnoreCase) != true
                || response.Content.Headers.ContentLength > MaxBytes)
            {
                return null;
            }

            var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
            return bytes.Length is > 0 and <= MaxBytes ? bytes : null;
        }
        finally
        {
            Gate.Release();
        }
    }

    private static BitmapFrame? Decode(byte[] bytes)
    {
        try
        {
            using var stream = new MemoryStream(bytes);
            var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            var frame = decoder.Frames.OrderByDescending(static f => f.PixelWidth).First();
            frame.Freeze();
            return frame;
        }
        catch (Exception ex) when (ex is NotSupportedException or FileFormatException or ArgumentException or InvalidOperationException or OverflowException)
        {
            return null;
        }
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("WinForge-Studio");
        return client;
    }
}
