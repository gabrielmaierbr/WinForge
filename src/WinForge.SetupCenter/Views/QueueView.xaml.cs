using System.Windows.Controls;

namespace WinForge.SetupCenter.Views;

public partial class QueueView : UserControl
{
    public QueueView() => InitializeComponent();

    /// <summary>Mantém a última linha do log visível.</summary>
    private void OnLogChanged(object sender, TextChangedEventArgs e) => Log.ScrollToEnd();
}
