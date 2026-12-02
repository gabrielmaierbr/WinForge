using System.Windows.Controls;
using Wpf.Ui.Abstractions.Controls;
using WinForge.Studio.ViewModels;

namespace WinForge.Studio.Views.Pages;

public partial class BuildIsoPage : Page, INavigableView<BuildIsoViewModel>, INavigationAware
{
    public BuildIsoPage(BuildIsoViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
    }

    public BuildIsoViewModel ViewModel { get; }

    public Task OnNavigatedToAsync()
    {
        ViewModel.Refresh();
        return Task.CompletedTask;
    }

    public Task OnNavigatedFromAsync() => Task.CompletedTask;
}
