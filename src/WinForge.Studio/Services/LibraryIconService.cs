using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WinForge.Windows.Installers;

namespace WinForge.Studio.Services;

/// <summary>
/// Ícone do programa tirado do instalador baixado, guardado em
/// <c>%LocalAppData%\WinForge\Library\_icons\&lt;wingetId&gt;.ico</c> (fora da pasta do instalador,
/// então não vai para a ISO). Sem ícone no instalador, o card mantém o símbolo da categoria.
/// </summary>
public static class LibraryIconService
{
    public static string IconFolder { get; } = Path.Combine(WingetDownloadService.DefaultCacheRoot, "_icons");

    public static Task<ImageSource?> LoadAsync(string wingetId, string installerPath, bool refresh) =>
        Task.Run<ImageSource?>(() => Load(wingetId, installerPath, refresh));

    private static BitmapFrame? Load(string wingetId, string installerPath, bool refresh)
    {
        if (wingetId.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            return null;
        }

        var cached = Path.Combine(IconFolder, wingetId + ".ico");
        try
        {
            if (refresh || !File.Exists(cached))
            {
                var bytes = InstallerIconExtractor.TryExtract(installerPath);
                if (bytes is null)
                {
                    return File.Exists(cached) ? Decode(cached) : null;
                }

                Directory.CreateDirectory(IconFolder);
                File.WriteAllBytes(cached, bytes);
            }

            return Decode(cached);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException
            or FileFormatException or ArgumentException or InvalidOperationException or OverflowException)
        {
            return null;
        }
    }

    /// <summary>Escolhe o maior quadro até 64 px (nítido no card de 24 px em telas com escala).</summary>
    private static BitmapFrame Decode(string path)
    {
        using var stream = File.OpenRead(path);
        var decoder = new IconBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        var frame = decoder.Frames
            .Where(static f => f.PixelWidth <= 64)
            .OrderByDescending(static f => f.PixelWidth)
            .ThenByDescending(static f => f.Format.BitsPerPixel)
            .FirstOrDefault() ?? decoder.Frames.OrderBy(static f => f.PixelWidth).First();
        frame.Freeze();
        return frame;
    }
}
