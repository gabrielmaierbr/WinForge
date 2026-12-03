using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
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

    /// <summary>Clicar em qualquer ponto do card marca ou desmarca o aplicativo (a caixa trata o próprio clique).</summary>
    private void OnCardClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: LibraryItemViewModel item } || !item.CanSelect)
        {
            return;
        }

        for (var node = e.OriginalSource as DependencyObject; node is not null && !ReferenceEquals(node, sender); node = node is Visual ? VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node))
        {
            if (node is ToggleButton)
            {
                return;
            }
        }

        item.IsSelected = !item.IsSelected;
        e.Handled = true;
    }
}
