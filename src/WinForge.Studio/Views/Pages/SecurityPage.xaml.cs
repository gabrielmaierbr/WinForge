using System.Windows.Controls;
using Wpf.Ui.Abstractions.Controls;
using WinForge.Studio.ViewModels;

namespace WinForge.Studio.Views.Pages;

public partial class SecurityPage : Page, INavigableView<SecurityViewModel>
{
    public SecurityPage(SecurityViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
    }

    public SecurityViewModel ViewModel { get; }
}
