namespace WinForge.Core.Layout;

/// <summary>Posição e tamanho iniciais de uma janela, em unidades independentes de dispositivo (DIP).</summary>
public readonly record struct WindowBounds(double Left, double Top, double Width, double Height);

/// <summary>
/// Cabe a janela na área útil do monitor (sem a barra de tarefas) e centraliza nela. Ex.: 1080p a 125% dá
/// cerca de 1536×816; a janela não pode passar disso, senão a barra de título ou as bordas ficam fora da tela.
/// </summary>
public static class WindowFit
{
    /// <summary>Folga em cada lado da área útil.</summary>
    public const double Margin = 24;

    public static WindowBounds Fit(double width, double height, double minWidth, double minHeight,
        double areaLeft, double areaTop, double areaWidth, double areaHeight)
    {
        var maxWidth = Math.Max(1, areaWidth - 2 * Margin);
        var maxHeight = Math.Max(1, areaHeight - 2 * Margin);

        // O mínimo do XAML cede à tela: melhor uma janela menor que uma barra de título inalcançável.
        var w = Math.Min(Math.Max(width, Math.Min(minWidth, maxWidth)), maxWidth);
        var h = Math.Min(Math.Max(height, Math.Min(minHeight, maxHeight)), maxHeight);
        return new WindowBounds(areaLeft + (areaWidth - w) / 2, areaTop + (areaHeight - h) / 2, w, h);
    }
}
