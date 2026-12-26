using CommunityToolkit.Mvvm.ComponentModel;

namespace WinForge.Studio.Services;

/// <summary>
/// Tarefa em andamento numa etapa: não dá para trocar de tela até ela terminar.
/// A janela principal liga e desliga; o menu lateral, "Anterior" e "Próxima etapa" obedecem.
/// </summary>
public sealed partial class NavigationLock : ObservableObject
{
    public static NavigationLock Current { get; } = new();

    [ObservableProperty]
    private bool _isLocked;
}
