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
        WinForge.Shared.AppIcon.Bind(this, source => TitleIcon.Source = source);
        var area = System.Windows.SystemParameters.WorkArea;
        var fit = WinForge.Core.Layout.WindowFit.Fit(Width, Height, MinWidth, MinHeight, area.Left, area.Top, area.Width, area.Height);
        WindowStartupLocation = System.Windows.WindowStartupLocation.Manual;
        MinWidth = Math.Min(MinWidth, fit.Width);
        MinHeight = Math.Min(MinHeight, fit.Height);
        (Left, Top, Width, Height) = (fit.Left, fit.Top, fit.Width, fit.Height);
        snackbar.SetSnackbarPresenter(SnackbarPresenter);
        // Abre na altura que mostra a página inteira sem rolar (se a tela permitir); de novo depois da chave OEM.
        Loaded += async (_, _) =>
        {
            WinForge.Shared.WindowAutoHeight.FitWhenLoaded(this, () => PageScroll);
            await viewModel.LoadOemKeyAsync().ConfigureAwait(true);
            WinForge.Shared.WindowAutoHeight.FitWhenLoaded(this, () => PageScroll);
        };
    }

    /// <summary>Menu de idioma, igual ao do Studio.</summary>
    private void OnLanguageClick(object sender, System.Windows.RoutedEventArgs e) => WinForge.Shared.LanguageMenu.Show(LanguageButton);
}
