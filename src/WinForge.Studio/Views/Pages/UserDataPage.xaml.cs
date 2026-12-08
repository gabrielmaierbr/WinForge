using System.Windows.Controls;
using Wpf.Ui.Abstractions.Controls;
using WinForge.UserDataBackup;

namespace WinForge.Studio.Views.Pages;

/// <summary>Etapa 9: backup dos arquivos, favoritos, .pst e impressoras deste computador antes de formatar.</summary>
public partial class UserDataPage : Page, INavigableView<UserDataBackupViewModel>
{
    public UserDataPage(UserDataBackupViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
    }

    public UserDataBackupViewModel ViewModel { get; }
}
