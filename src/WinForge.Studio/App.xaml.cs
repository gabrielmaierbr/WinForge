using System.Windows;
using System.Windows.Media;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using WinForge.Core.Contracts;
using WinForge.Deployment.Build;
using WinForge.Deployment.Iso;
using WinForge.Application.Installers;
using WinForge.Windows.Iso;
using WinForge.Windows.Security;
using Wpf.Ui;
using Wpf.Ui.Appearance;
using Wpf.Ui.DependencyInjection;
using WinForge.Studio.Services;
using WinForge.Studio.ViewModels;
using WinForge.Studio.Views;
using WinForge.Studio.Views.Pages;

namespace WinForge.Studio;

/// <summary>Composition root do Studio (docs/02-arquitetura.md).</summary>
public partial class App : System.Windows.Application
{
    /// <summary>Cor de destaque da marca (azul dos conceitos de UI), independente do Windows.</summary>
    private static readonly Color BrandAccent = Color.FromRgb(0x00, 0x78, 0xD4);

    private readonly IHost _host = CreateHost();

    private static IHost CreateHost()
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            ContentRootPath = AppContext.BaseDirectory,
        });

        var services = builder.Services;
        services.AddNavigationViewPageProvider();
        services.AddSingleton<INavigationService, NavigationService>();

        services.AddSingleton<ProjectSession>();
        services.AddSingleton<IDialogService, DialogService>();
        services.AddSingleton<ISnackbarService, SnackbarService>();
        services.AddSingleton<IToastService, ToastService>();
        services.AddSingleton<IIsoMounter, PowerShellIsoMounter>();
        services.AddSingleton<IsoInspector>();
        services.AddSingleton<IsoBuildPipeline>();
        services.AddSingleton<ISignatureInspector, AuthenticodeInspector>();
        services.AddSingleton<PackageFolderImportService>();

        services.AddSingleton<MainWindow>();
        services.AddSingleton<HomeViewModel>();
        services.AddSingleton<ApplicationsViewModel>();
        services.AddSingleton<IsoSourceViewModel>();
        services.AddSingleton<WindowsSettingsViewModel>();
        services.AddSingleton<AccountsViewModel>();
        services.AddSingleton<ExportViewModel>();
        services.AddSingleton<DebloatViewModel>();
        services.AddSingleton<PersonalizationViewModel>();
        services.AddSingleton<SecurityViewModel>();
        services.AddSingleton<BuildIsoViewModel>();
        services.AddSingleton<UsbViewModel>();
        services.AddSingleton<DriversViewModel>();
        services.AddSingleton(sp => new WinForge.UserDataBackup.UserDataBackupViewModel(false,
            (title, message) => sp.GetRequiredService<IToastService>().Success(title, message)));
        services.AddSingleton<UpdateViewModel>();

        services.AddSingleton<HomePage>();
        services.AddSingleton<IsoSourcePage>();
        services.AddSingleton<WindowsPage>();
        services.AddSingleton<AccountsPage>();
        services.AddSingleton<PersonalizationPage>();
        services.AddSingleton<SecurityPage>();
        services.AddSingleton<DebloatPage>();
        services.AddSingleton<ApplicationsPage>();
        services.AddSingleton<DriversPage>();
        services.AddSingleton<UserDataPage>();
        services.AddSingleton<ExportPage>();
        services.AddSingleton<BuildIsoPage>();
        services.AddSingleton<UsbPage>();

        return builder.Build();
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        WinForge.Shared.UiText.Install();
        WinForge.Shared.InputBehavior.Install();
        ApplicationAccentColorManager.Apply(BrandAccent, ApplicationTheme.Dark);
        await _host.StartAsync().ConfigureAwait(true);
        _host.Services.GetRequiredService<MainWindow>().Show();
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        await _host.StopAsync().ConfigureAwait(true);
        _host.Dispose();
        base.OnExit(e);
    }
}
