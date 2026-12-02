using System.Windows.Controls;
using Wpf.Ui.Abstractions.Controls;
using WinForge.Studio.ViewModels;

namespace WinForge.Studio.Views.Pages;

public partial class AccountsPage : Page, INavigableView<AccountsViewModel>
{
    public AccountsPage(AccountsViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
    }

    public AccountsViewModel ViewModel { get; }
}
