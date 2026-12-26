using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Wpf.Ui;
using Wpf.Ui.Abstractions;
using Wpf.Ui.Controls;
using WinForge.Studio.Services;
using WinForge.Studio.Views.Pages;

namespace WinForge.Studio.Views;

public partial class MainWindow : FluentWindow
{
    public MainWindow(INavigationViewPageProvider pageProvider, INavigationService navigationService, ISnackbarService snackbarService,
        ViewModels.UpdateViewModel updates, ViewModels.IsoSourceViewModel iso, ViewModels.ApplicationsViewModel apps,
        ViewModels.DriversViewModel drivers, ViewModels.BuildIsoViewModel build, ViewModels.UsbViewModel usb,
        WinForge.UserDataBackup.UserDataBackupViewModel userData)
    {
        ArgumentNullException.ThrowIfNull(updates);
        ArgumentNullException.ThrowIfNull(snackbarService);
        ArgumentNullException.ThrowIfNull(pageProvider);
        ArgumentNullException.ThrowIfNull(navigationService);

        InitializeComponent();
        WinForge.Shared.AppIcon.Bind(this, source => TitleIcon.Source = source);
        FitToWorkArea();
        SizeChanged += (_, e) => UpdatePane(e.NewSize.Width);
        RootNavigation.SetPageProviderService(pageProvider);
        navigationService.SetNavigationControl(RootNavigation);
        snackbarService.SetSnackbarPresenter(SnackbarPresenter);
        Loaded += (_, _) => RootNavigation.Navigate(typeof(HomePage));
        // Rede de segurança: qualquer caminho que tente trocar de tela durante uma tarefa é cancelado.
        RootNavigation.Navigating += (_, e) => e.Cancel |= NavigationLock.Current.IsLocked;
        RootNavigation.Navigated += (_, e) => Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => ScrollToTop(e.Page as DependencyObject));

        // Tarefa demorada em andamento: indicador ao lado do nome da aba, visível de qualquer tela.
        TrackBusy(NavIso, iso, () => iso.IsBusy);
        TrackBusy(NavApps, apps, () => apps.IsBusy);
        TrackBusy(NavDrivers, drivers, () => drivers.IsBusy);
        TrackBusy(NavUserData, userData, () => userData.IsBusy);
        TrackBusy(NavBuild, build, () => build.IsBuilding);
        TrackBusy(NavUsb, usb, () => usb.IsWritingUsb);

        // A barra de título usa o ViewModel de atualizações; a verificação roda em segundo plano ao abrir.
        TitleBar.DataContext = updates;
        ContentRendered += async (_, _) =>
        {
            await updates.CheckSilentlyAsync().ConfigureAwait(true);
            await updates.AfterStartupAsync(Environment.GetCommandLineArgs()).ConfigureAwait(true);
        };
    }

    private readonly List<(NavigationViewItem Item, Func<bool> IsBusy)> _tasks = [];

    /// <summary>Com uma tarefa em andamento, só a aba dela fica ativa: não dá para voltar nem avançar antes de acabar.</summary>
    private void UpdateNavigationLock()
    {
        var busy = _tasks.Where(static t => t.IsBusy()).Select(static t => t.Item).ToList();
        var locked = busy.Count > 0;
        if (NavigationLock.Current.IsLocked == locked)
        {
            return;
        }

        NavigationLock.Current.IsLocked = locked;
        foreach (var item in RootNavigation.MenuItems.OfType<NavigationViewItem>())
        {
            item.IsEnabled = !locked || busy.Contains(item);
        }
    }

    /// <summary>
    /// Troca o texto da aba por texto + anel de progresso, mostrado enquanto <paramref name="isBusy"/> for verdadeiro,
    /// e trava a navegação nesse período.
    /// </summary>
    private void TrackBusy(NavigationViewItem item, System.ComponentModel.INotifyPropertyChanged source, Func<bool> isBusy)
    {
        var text = new System.Windows.Controls.TextBlock { Text = item.Content as string ?? string.Empty, VerticalAlignment = VerticalAlignment.Center };
        var ring = new ProgressRing
        {
            IsIndeterminate = true,
            Width = 14,
            Height = 14,
            Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed,
        };
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        panel.Children.Add(text);
        panel.Children.Add(ring);
        item.Content = panel;
        _tasks.Add((item, isBusy));
        void Update()
        {
            var busy = isBusy();
            ring.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
            item.ToolTip = busy ? "Em andamento" : null;
            UpdateNavigationLock();
        }

        // Aviso vindo de outra thread (progresso de tarefa em segundo plano): atualiza pela thread da interface.
        source.PropertyChanged += (_, _) =>
        {
            if (ring.Dispatcher.CheckAccess())
            {
                Update();
            }
            else
            {
                ring.Dispatcher.BeginInvoke(Update);
            }
        };
    }

    /// <summary>Menu de idioma (compartilhado com Setup Center e Drivers).</summary>
    private void OnLanguageClick(object sender, RoutedEventArgs e) => WinForge.Shared.LanguageMenu.Show(LanguageButton);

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
        var fit = WinForge.Core.Layout.WindowFit.Fit(Width, Height, MinWidth, MinHeight, area.Left, area.Top, area.Width, area.Height);
        WindowStartupLocation = System.Windows.WindowStartupLocation.Manual;
        MinWidth = Math.Min(MinWidth, fit.Width);
        MinHeight = Math.Min(MinHeight, fit.Height);
        (Left, Top, Width, Height) = (fit.Left, fit.Top, fit.Width, fit.Height);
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

    private static DependencyObject? TreeParent(DependencyObject node) =>
        node is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node);

    /// <summary>Cada aba abre sempre no topo, mesmo se já tinha sido rolada antes (as páginas ficam em cache).</summary>
    private static void ScrollToTop(DependencyObject? page)
    {
        for (var node = page; node is not null; node = TreeParent(node))
        {
            if (node is ScrollViewer viewer)
            {
                viewer.ScrollToTop();
            }
        }

        if (page is not null)
        {
            ScrollDescendantsToTop(page);
        }
    }

    private static void ScrollDescendantsToTop(DependencyObject node)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
        {
            var child = VisualTreeHelper.GetChild(node, i);
            if (child is ScrollViewer viewer)
            {
                viewer.ScrollToTop();
            }

            ScrollDescendantsToTop(child);
        }
    }

    /// <summary>Navegação usada pelo botão "Próxima etapa" das páginas.</summary>
    public bool NavigateTo(Type pageType) => RootNavigation.Navigate(pageType);
}
