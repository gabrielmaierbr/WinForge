using CommunityToolkit.Mvvm.ComponentModel;
using WinForge.Core.Debloat;

namespace WinForge.Studio.ViewModels;

public sealed partial class DebloatOptionViewModel(DebloatItem item) : ObservableObject
{
    [ObservableProperty]
    private bool _isSelected;

    public DebloatItem Item { get; } = item;

    public string Label => Item.Label;

    public bool HighImpact => Item.HighImpact;

    public bool Beta => Item.Beta;

    public string Details => string.Join(Environment.NewLine, Item.Targets.Select(static t => $"{t.Kind}: {t.Identifier}"))
        + (Item.HighImpact ? Environment.NewLine + "Alto impacto: confira antes de remover." : string.Empty);
}
