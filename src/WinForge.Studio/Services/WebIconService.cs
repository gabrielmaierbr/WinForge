using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace WinForge.Studio.Services;

/// <summary>
/// Ícone de cada item da biblioteca, embutido no Studio (<c>Assets\LibraryIcons</c>). Nenhuma requisição
/// na web: sem o arquivo, o card usa o ícone do instalador baixado ou o símbolo da categoria.
/// Nada daqui vai para a ISO nem para o Setup Center.
/// </summary>
public static class WebIconService
{
    /// <summary>Prefixo do <c>IconUrl</c> do catálogo para um arquivo embutido.</summary>
    public const string BundledPrefix = "bundled:";

    public static Task<ImageSource?> LoadAsync(string iconUrl, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(iconUrl);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<ImageSource?>(iconUrl.StartsWith(BundledPrefix, StringComparison.Ordinal) ? LoadBundled(iconUrl[BundledPrefix.Length..]) : null);
    }

    private static BitmapImage? LoadBundled(string fileName)
    {
        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.UriSource = new Uri($"pack://application:,,,/WinForge.Studio;component/Assets/LibraryIcons/{fileName}", UriKind.Absolute);
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or UriFormatException or FileFormatException)
        {
            return null;
        }
    }
}
