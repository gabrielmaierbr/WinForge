using System.Windows.Controls;
using Wpf.Ui.Abstractions.Controls;
using WinForge.Studio.ViewModels;

namespace WinForge.Studio.Views.Pages;

public partial class WindowsPage : Page, INavigableView<WindowsSettingsViewModel>
{
    public WindowsPage(WindowsSettingsViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
    }

    public WindowsSettingsViewModel ViewModel { get; }
}
