using CommunityToolkit.Mvvm.ComponentModel;
using Wpf.Ui;

namespace WinForge.SetupCenter.ViewModels;

/// <summary>Alterna entre a fila (primeira tela) e o painel opcional que vem depois dela.</summary>
public sealed partial class ShellViewModel : ObservableObject
{
    private readonly ISnackbarService _snackbar;
    private PanelViewModel? _panel;

    [ObservableProperty]
    private object _current;

    public ShellViewModel(QueueViewModel queue, ISnackbarService snackbar)
    {
        ArgumentNullException.ThrowIfNull(queue);
        Queue = queue;
        _snackbar = snackbar;
        _current = queue;
        queue.ContinueRequested += (_, _) => ShowPanel();
    }

    public QueueViewModel Queue { get; }

    public bool IsDemo => Queue.IsDemo;

    private void ShowPanel()
    {
        if (_panel is null)
        {
            _panel = new PanelViewModel(Queue, _snackbar);
            _panel.BackToQueueRequested += (_, _) => Current = Queue;
            _ = _panel.StartAsync();
        }

        _panel.RefreshApps();
        Current = _panel;
    }
}
