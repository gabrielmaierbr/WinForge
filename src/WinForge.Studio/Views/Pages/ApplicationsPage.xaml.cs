using System.Windows.Controls;
using Wpf.Ui.Abstractions.Controls;
using WinForge.Studio.ViewModels;

namespace WinForge.Studio.Views.Pages;

public partial class ApplicationsPage : Page, INavigableView<ApplicationsViewModel>
{
    public ApplicationsPage(ApplicationsViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
    }

    public ApplicationsViewModel ViewModel { get; }
}
