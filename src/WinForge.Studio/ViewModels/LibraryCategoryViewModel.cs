using Wpf.Ui.Controls;

namespace WinForge.Studio.ViewModels;

/// <summary>Grupo da biblioteca exibido como seção (Runtimes, Navegadores, Games...).</summary>
public sealed record LibraryCategoryViewModel(string Name, IReadOnlyList<LibraryItemViewModel> Items)
{
    public SymbolRegular Icon => LibraryItemViewModel.CategoryIcon(Name);
}
