using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace WinForge.Shared;

/// <summary>
/// Ajusta a altura da janela ao conteúdo de uma área com rolagem: cresce (ou encolhe) o necessário para a área
/// não precisar rolar, sem passar da área útil do monitor nem ficar abaixo do mínimo, e mantém a janela centralizada.
/// </summary>
internal static class WindowAutoHeight
{
    private const double ScreenMargin = 24;

    /// <summary>Mede depois do layout (prioridade Loaded) e ajusta uma vez.</summary>
    public static void FitWhenLoaded(Window window, Func<ScrollViewer?> scroll)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(scroll);
        window.Dispatcher.BeginInvoke(() => Fit(window, scroll()), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    public static void Fit(Window window, ScrollViewer? scroll)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (scroll is null || scroll.ViewportHeight <= 0 || window.WindowState != WindowState.Normal)
        {
            return;
        }

        var missing = scroll.ExtentHeight - scroll.ViewportHeight;
        if (Math.Abs(missing) < 1)
        {
            return;
        }

        var area = SystemParameters.WorkArea;
        var max = Math.Max(window.MinHeight, area.Height - (2 * ScreenMargin));
        var height = Math.Clamp(Math.Ceiling(window.ActualHeight + missing), window.MinHeight, max);
        if (Math.Abs(height - window.ActualHeight) < 1)
        {
            return;
        }

        var center = window.Top + (window.ActualHeight / 2);
        window.Height = height;
        window.Top = Math.Clamp(center - (height / 2), area.Top + ScreenMargin, area.Bottom - ScreenMargin - height);
    }

    /// <summary>Primeiro ScrollViewer dentro do elemento (ex.: o de uma ListBox).</summary>
    public static ScrollViewer? FindScrollViewer(DependencyObject? root)
    {
        if (root is null)
        {
            return null;
        }

        if (root is ScrollViewer viewer)
        {
            return viewer;
        }

        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            if (FindScrollViewer(VisualTreeHelper.GetChild(root, i)) is { } found)
            {
                return found;
            }
        }

        return null;
    }
}
