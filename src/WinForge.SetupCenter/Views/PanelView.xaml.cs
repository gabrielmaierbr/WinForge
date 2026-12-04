using System.Windows.Controls;

namespace WinForge.SetupCenter.Views;

public partial class PanelView : UserControl
{
    public PanelView() => InitializeComponent();

    /// <summary>Cada seção abre no topo, como as abas do Studio.</summary>
    private void OnSectionChanged(object sender, SelectionChangedEventArgs e) => ContentScroll.ScrollToTop();
}
