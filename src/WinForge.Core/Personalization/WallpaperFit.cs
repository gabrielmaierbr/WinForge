namespace WinForge.Core.Personalization;

/// <summary>Ajuste do papel de parede da área de trabalho (valores de WallpaperStyle/TileWallpaper).</summary>
public enum WallpaperFit
{
    Fill,
    Fit,
    Stretch,
    Center,
    Span,
}

public static class WallpaperFiles
{
    /// <summary>Formatos aceitos para papel de parede e tela de bloqueio.</summary>
    public static IReadOnlyList<string> Extensions { get; } = [".jpg", ".jpeg", ".png", ".bmp"];

    public static bool IsSupported(string? path) =>
        !string.IsNullOrWhiteSpace(path) && Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    /// <summary>Endereço da internet (http/https) em vez de arquivo do PC: baixado no computador durante a instalação.</summary>
    public static bool IsUrl(string? value) =>
        value is not null && (value.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || value.StartsWith("http://", StringComparison.OrdinalIgnoreCase));

    /// <summary>Motivo para recusar a URL, ou nulo quando serve.</summary>
    public static string? ValidateUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return "Informe o endereço da imagem.";
        }

        if (url.Length > 2000 || url.Any(static c => char.IsWhiteSpace(c) || char.IsControl(c) || c is '"' or '\'' or '`'))
        {
            return "Endereço da imagem inválido (sem espaços nem aspas).";
        }

        return Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp) && uri.Host.Length > 0
            ? null
            : "Endereço da imagem inválido. Use um link que comece com https://";
    }

    /// <summary>Extensão do arquivo baixado: a do endereço quando é de imagem, senão .jpg.</summary>
    public static string UrlExtension(string url)
    {
        var path = Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.AbsolutePath : string.Empty;
        var ext = Path.GetExtension(path).ToLowerInvariant();
        return Extensions.Contains(ext, StringComparer.Ordinal) ? ext : ".jpg";
    }

    /// <summary>(WallpaperStyle, TileWallpaper) gravados no perfil do usuário.</summary>
    public static (string Style, string Tile) Registry(WallpaperFit fit) => fit switch
    {
        WallpaperFit.Fit => ("6", "0"),
        WallpaperFit.Stretch => ("2", "0"),
        WallpaperFit.Center => ("0", "0"),
        WallpaperFit.Span => ("22", "0"),
        _ => ("10", "0"),
    };
}
