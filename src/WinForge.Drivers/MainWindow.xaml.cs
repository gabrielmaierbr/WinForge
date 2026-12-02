using WinForge.Drivers.ViewModels;
using Wpf.Ui;
using Wpf.Ui.Controls;

namespace WinForge.Drivers;

public partial class MainWindow : FluentWindow
{
    public MainWindow(DriversToolViewModel viewModel, ISnackbarService snackbar)
    {
        ArgumentNullException.ThrowIfNull(snackbar);
        DataContext = viewModel;
        InitializeComponent();
        snackbar.SetSnackbarPresenter(SnackbarPresenter);
    }
}
