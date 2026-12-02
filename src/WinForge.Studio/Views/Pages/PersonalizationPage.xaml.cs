using System.Windows.Controls;
using Wpf.Ui.Abstractions.Controls;
using WinForge.Studio.ViewModels;

namespace WinForge.Studio.Views.Pages;

public partial class PersonalizationPage : Page, INavigableView<PersonalizationViewModel>
{
    public PersonalizationPage(PersonalizationViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
    }

    public PersonalizationViewModel ViewModel { get; }
}
