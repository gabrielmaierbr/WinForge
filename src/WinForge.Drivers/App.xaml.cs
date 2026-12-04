using System.Windows;
using System.Windows.Media;
using WinForge.Drivers.ViewModels;
using Wpf.Ui;
using Wpf.Ui.Appearance;

namespace WinForge.Drivers;

/// <summary>
/// WinForge Drivers: backup dos drivers deste computador e instalação a partir de um backup.
/// Executável avulso (pendrive). <c>--demo</c> simula a instalação (nada é instalado).
/// </summary>
public partial class App : System.Windows.Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        WinForge.Shared.UiText.Install();
        WinForge.Shared.InputBehavior.Install();
        ApplicationAccentColorManager.Apply(Color.FromRgb(0x00, 0x78, 0xD4), ApplicationTheme.Dark);
        var demo = e.Args.Any(static a => a.Equals("--demo", StringComparison.OrdinalIgnoreCase));
        var snackbar = new SnackbarService();
        var window = new MainWindow(new DriversToolViewModel(demo, snackbar), snackbar);
        MainWindow = window;
        window.Show();
    }
}
