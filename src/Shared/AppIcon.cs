using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace WinForge.Shared;

/// <summary>
/// Ícone da barra de título: usa o quadro do icon.ico com o tamanho exato da tela (16 px a 100%, 20 px a 125%...),
/// em vez de reduzir uma imagem grande (o que borra os vãos entre os quadrados).
/// </summary>
internal static class AppIcon
{
    private static readonly Uri Source = new("pack://application:,,,/Assets/icon.ico");
    private static IReadOnlyList<BitmapFrame>? _frames;

    /// <summary>Quadro com pelo menos <paramref name="pixels"/> de largura (o menor que serve).</summary>
    public static ImageSource Frame(double pixels)
    {
        _frames ??= [.. new IconBitmapDecoder(Source, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames.OrderBy(static f => f.PixelWidth)];
        var wanted = (int)Math.Ceiling(pixels - 0.01);
        return _frames.FirstOrDefault(f => f.PixelWidth >= wanted) ?? _frames[^1];
    }

    /// <summary>Entrega o quadro certo para a escala do monitor (também ao trocar de monitor).</summary>
    public static void Bind(Window window, Action<ImageSource> apply, double size = 16)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(apply);
        void Update(double scale) => apply(Frame(size * scale));
        apply(Frame(size));
        window.Loaded += (_, _) => Update(VisualTreeHelper.GetDpi(window).DpiScaleX);
        window.DpiChanged += (_, e) => Update(e.NewDpi.DpiScaleX);
    }
}
