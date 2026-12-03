using CommunityToolkit.Mvvm.ComponentModel;

namespace WinForge.Studio.Models;

/// <summary>Caixa de seleção de uma lista (ex.: efeitos visuais, pastas do Iniciar). Avisa quem a criou ao mudar.</summary>
public sealed partial class CheckOption<T> : ObservableObject
{
    private readonly Action _changed;
    private bool _silent;

    [ObservableProperty]
    private bool _isChecked;

    public CheckOption(T value, string label, Action changed)
    {
        Value = value;
        Label = label;
        _changed = changed;
    }

    public T Value { get; }

    public string Label { get; }

    /// <summary>Muda sem avisar (carga do projeto).</summary>
    public void Set(bool value)
    {
        _silent = true;
        IsChecked = value;
        _silent = false;
    }

    partial void OnIsCheckedChanged(bool value)
    {
        if (!_silent)
        {
            _changed();
        }
    }
}
