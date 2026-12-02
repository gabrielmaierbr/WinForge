using System.Windows.Controls;
using Wpf.Ui.Abstractions.Controls;
using WinForge.Studio.ViewModels;

namespace WinForge.Studio.Views.Pages;

public partial class IsoSourcePage : Page, INavigableView<IsoSourceViewModel>
{
    public IsoSourcePage(IsoSourceViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
    }

    public IsoSourceViewModel ViewModel { get; }
}
