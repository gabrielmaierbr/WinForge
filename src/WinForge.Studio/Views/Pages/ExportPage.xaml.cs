using System.Windows.Controls;
using Wpf.Ui.Abstractions.Controls;
using WinForge.Studio.ViewModels;

namespace WinForge.Studio.Views.Pages;

public partial class ExportPage : Page, INavigableView<ExportViewModel>, INavigationAware
{
    public ExportPage(ExportViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
    }

    public ExportViewModel ViewModel { get; }

    public Task OnNavigatedToAsync()
    {
        ViewModel.Refresh();
        return Task.CompletedTask;
    }

    public Task OnNavigatedFromAsync() => Task.CompletedTask;
}
