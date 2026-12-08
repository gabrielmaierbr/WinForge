using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinForge.Core.Debloat;
using WinForge.Studio.Services;

namespace WinForge.Studio.ViewModels;

/// <summary>Debloat seletivo: nada marcado por padrão; cada item marcado é removido via PowerShell no specialize.</summary>
public sealed partial class DebloatViewModel : ObservableObject
{
    private readonly ProjectSession _session;
    private readonly IDialogService _dialogs;
    private bool _loading;

    [ObservableProperty]
    private string _summary = string.Empty;

    [ObservableProperty]
    private bool _hasHighImpact;

    /// <summary>Itens de alto impacto marcados: um por linha no fim da página.</summary>
    public ObservableCollection<string> HighImpactItems { get; } = [];

    public DebloatViewModel(ProjectSession session, IDialogService dialogs)
    {
        ArgumentNullException.ThrowIfNull(session);
        _session = session;
        _dialogs = dialogs;
        // Nomes em português (como aparecem no Windows), em ordem alfabética.
        var order = StringComparer.Create(System.Globalization.CultureInfo.GetCultureInfo("pt-BR"), ignoreCase: true);
        foreach (var item in DebloatCatalog.All.OrderBy(static i => i.Label, order))
        {
            var option = new DebloatOptionViewModel(item);
            option.PropertyChanged += OnOptionChanged;
            Options.Add(option);
        }

        session.ProjectReplaced += (_, _) => Load();
        Load();
    }

    public ObservableCollection<DebloatOptionViewModel> Options { get; } = [];

    [RelayCommand]
    private void SelectAll()
    {
        if (!_dialogs.Confirm("Marcar todos",
                $"Marcar os {DebloatCatalog.All.Count} itens remove também Microsoft Store, Terminal, Bloco de Notas, Paint, Calculadora e recursos de acessibilidade. Continuar?"))
        {
            return;
        }

        SetAll(true);
    }

    [RelayCommand]
    private void DeselectAll() => SetAll(false);

    private void SetAll(bool value)
    {
        _loading = true;
        foreach (var option in Options)
        {
            option.IsSelected = value;
        }

        _loading = false;
        Push();
    }

    private void OnOptionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!_loading && e.PropertyName == nameof(DebloatOptionViewModel.IsSelected))
        {
            Push();
        }
    }

    private void Push()
    {
        string[] ids = [.. Options.Where(static o => o.IsSelected).Select(static o => o.Item.Id)];
        _session.Update(p => p with { Debloat = new DebloatSettings(ids) });
        Refresh();
    }

    private void Load()
    {
        _loading = true;
        var selected = new HashSet<string>(_session.Project.Debloat.SelectedIds, StringComparer.Ordinal);
        foreach (var option in Options)
        {
            option.IsSelected = selected.Contains(option.Item.Id);
        }

        _loading = false;
        Refresh();
    }

    private void Refresh()
    {
        var count = Options.Count(static o => o.IsSelected);
        Summary = count switch
        {
            0 => "Nenhum item marcado",
            1 => "1 item marcado",
            _ => $"{count} itens marcados",
        };

        var high = Options.Where(static o => o.IsSelected && o.HighImpact).Select(static o => o.Label).ToList();
        HasHighImpact = high.Count > 0;
        HighImpactItems.Clear();
        foreach (var label in high)
        {
            HighImpactItems.Add(label);
        }
    }
}
