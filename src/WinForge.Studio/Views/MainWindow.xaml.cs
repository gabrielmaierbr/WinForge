using Wpf.Ui;
using Wpf.Ui.Abstractions;
using Wpf.Ui.Controls;
using WinForge.Studio.Views.Pages;

namespace WinForge.Studio.Views;

public partial class MainWindow : FluentWindow
{
    public MainWindow(INavigationViewPageProvider pageProvider, INavigationService navigationService, ISnackbarService snackbarService,
        ViewModels.UpdateViewModel updates)
    {
        ArgumentNullException.ThrowIfNull(updates);
        ArgumentNullException.ThrowIfNull(snackbarService);
        ArgumentNullException.ThrowIfNull(pageProvider);
        ArgumentNullException.ThrowIfNull(navigationService);

        InitializeComponent();
        FitToWorkArea();
        SizeChanged += (_, e) => UpdatePane(e.NewSize.Width);
        RootNavigation.SetPageProviderService(pageProvider);
        navigationService.SetNavigationControl(RootNavigation);
        snackbarService.SetSnackbarPresenter(SnackbarPresenter);
        Loaded += (_, _) => RootNavigation.Navigate(typeof(HomePage));

        // A barra de título usa o ViewModel de atualizações; a verificação roda em segundo plano ao abrir.
        TitleBar.DataContext = updates;
        ContentRendered += async (_, _) =>
        {
            await updates.CheckSilentlyAsync().ConfigureAwait(true);
            await updates.AfterStartupAsync(Environment.GetCommandLineArgs()).ConfigureAwait(true);
        };
    }

    /// <summary>Largura da janela abaixo da qual o menu lateral fica recolhido (só ícones).</summary>
    private const double CompactPaneThreshold = 1180;

    private bool? _paneWide;

    /// <summary>
    /// Ajusta o tamanho inicial à área útil do monitor (ex.: 1366×768 com barra de tarefas),
    /// mantendo margem e centralizando.
    /// </summary>
    private void FitToWorkArea()
    {
        var area = System.Windows.SystemParameters.WorkArea;
        Width = Math.Max(MinWidth, Math.Min(Width, area.Width - 32));
        Height = Math.Max(MinHeight, Math.Min(Height, area.Height - 32));
        UpdatePane(Width);
    }

    /// <summary>Recolhe o menu em janelas estreitas e reabre ao alargar (só quando cruza o limite).</summary>
    private void UpdatePane(double width)
    {
        var wide = width >= CompactPaneThreshold;
        if (_paneWide != wide)
        {
            _paneWide = wide;
            RootNavigation.IsPaneOpen = wide;
        }
    }

    /// <summary>Navegação usada pelo botão "Próxima etapa" das páginas.</summary>
    public bool NavigateTo(Type pageType) => RootNavigation.Navigate(pageType);
}
