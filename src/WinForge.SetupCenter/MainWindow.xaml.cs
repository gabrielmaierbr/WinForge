using System.ComponentModel;
using WinForge.SetupCenter.ViewModels;
using Wpf.Ui;
using Wpf.Ui.Controls;

namespace WinForge.SetupCenter;

public partial class MainWindow : FluentWindow
{
    private readonly QueueViewModel _viewModel;

    public MainWindow(ShellViewModel shell, ISnackbarService snackbar)
    {
        ArgumentNullException.ThrowIfNull(shell);
        ArgumentNullException.ThrowIfNull(snackbar);
        _viewModel = shell.Queue;
        DataContext = shell;
        InitializeComponent();
        snackbar.SetSnackbarPresenter(SnackbarPresenter);
    }

    /// <summary>Fechar durante uma instalação não mata o instalador: avisa e mantém a janela.</summary>
    protected override void OnClosing(CancelEventArgs e)
    {
        if (_viewModel.IsRunning && !_viewModel.IsDemo)
        {
            var close = System.Windows.MessageBox.Show(
                "Um aplicativo está sendo instalado. Fechar agora não interrompe o instalador; a fila continua de onde parou quando o Setup Center for aberto de novo.\n\nFechar mesmo assim?",
                "WinForge Setup Center", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Warning);
            e.Cancel = close != System.Windows.MessageBoxResult.Yes;
        }

        base.OnClosing(e);
    }
}
