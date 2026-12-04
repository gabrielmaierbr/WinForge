using System.Windows;
using System.Windows.Controls;

namespace WinForge.SetupCenter.Views;

public partial class PanelView : UserControl
{
    private bool _fitted;

    public PanelView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    /// <summary>Na primeira vez, a janela ganha a altura exata para todas as abas sem rolar (se a tela permitir).</summary>
    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_fitted || Window.GetWindow(this) is not { } window)
        {
            return;
        }

        _fitted = true;
        WinForge.Shared.WindowAutoHeight.FitWhenLoaded(window, () => WinForge.Shared.WindowAutoHeight.FindScrollViewer(Nav));
    }

    /// <summary>Cada seção abre no topo, como as abas do Studio.</summary>
    private void OnSectionChanged(object sender, SelectionChangedEventArgs e) => ContentScroll.ScrollToTop();
}
