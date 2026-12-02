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
