using System.Windows;
using System.Windows.Media;
using WinForge.SetupCenter.Services;
using WinForge.SetupCenter.ViewModels;
using Wpf.Ui;
using Wpf.Ui.Appearance;

namespace WinForge.SetupCenter;

/// <summary>
/// WinForge Setup Center: instala a fila no primeiro desktop do Windows instalado.
/// <c>--demo</c> mostra a fila com instalações simuladas (nada é instalado).
/// </summary>
public partial class App : System.Windows.Application
{
    private static Mutex? _singleInstance;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        WinForge.Shared.UiText.Install();
        WinForge.Shared.InputBehavior.Install();
        var options = SetupCenterOptions.Parse(e.Args);
        if (!options.Demo)
        {
            StartupLog.Write(Elevation.IsAdministrator() ? "Aberto como administrador" : "Aberto sem elevação; pedindo elevação");
        }

        // Instalar aplicativos, drivers e ler BitLocker/TPM exige administrador: reabre elevado.
        // A demonstração não instala nada e roda sem elevação.
        if (!options.Demo && !Elevation.IsAdministrator())
        {
            if (!Elevation.RelaunchElevated(e.Args))
            {
                System.Windows.MessageBox.Show("O WinForge Setup Center precisa de permissão de administrador para instalar os aplicativos e drivers.",
                    "WinForge Setup Center", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
            }

            Shutdown();
            return;
        }

        // Uma única instância por computador evita duas filas instalando ao mesmo tempo.
        _singleInstance = new Mutex(initiallyOwned: true, @"Global\WinForge.SetupCenter", out var createdNew);
        if (!createdNew)
        {
            StartupLog.Write("Outra instância já está aberta; fechando");
            Shutdown();
            return;
        }

        ApplicationAccentColorManager.Apply(Color.FromRgb(0x00, 0x78, 0xD4), ApplicationTheme.Dark);

        var queue = new QueueViewModel(options);
        var snackbar = new SnackbarService();
        var window = new MainWindow(new ShellViewModel(queue, snackbar), snackbar);
        MainWindow = window;
        window.Show();
        await queue.StartAsync().ConfigureAwait(true);
    }
}
