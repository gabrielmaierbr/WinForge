using System.Windows.Controls;
using Wpf.Ui.Abstractions.Controls;
using WinForge.Studio.ViewModels;

namespace WinForge.Studio.Views.Pages;

public partial class DebloatPage : Page, INavigableView<DebloatViewModel>
{
    public DebloatPage(DebloatViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
    }

    public DebloatViewModel ViewModel { get; }
}
