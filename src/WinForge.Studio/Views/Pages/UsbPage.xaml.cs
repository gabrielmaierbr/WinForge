using System.Windows.Controls;
using Wpf.Ui.Abstractions.Controls;
using WinForge.Studio.ViewModels;

namespace WinForge.Studio.Views.Pages;

public partial class UsbPage : Page, INavigableView<UsbViewModel>, INavigationAware
{
    public UsbPage(UsbViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
    }

    public UsbViewModel ViewModel { get; }

    public Task OnNavigatedToAsync()
    {
        ViewModel.ListUsbOnce();
        return Task.CompletedTask;
    }

    public Task OnNavigatedFromAsync() => Task.CompletedTask;
}
