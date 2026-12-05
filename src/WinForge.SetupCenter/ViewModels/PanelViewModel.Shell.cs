using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinForge.Core.Shell;
using WinForge.Windows.Shell;
using WinForge.Core.Text;

namespace WinForge.SetupCenter.ViewModels;

/// <summary>Atalho do Menu Iniciar que pode ser fixado. Nada marcado por padrão.</summary>
public sealed partial class PinRow(StartShortcut shortcut) : ObservableObject
{
    [ObservableProperty] private bool _taskbar;
    [ObservableProperty] private bool _start;

    public StartShortcut Shortcut { get; } = shortcut;

    public string Name => Shortcut.Name;
}

/// <summary>Opção da lista de padrões: <see cref="App"/> nulo = não alterar (Preserve).</summary>
public sealed record DefaultAppOption(string Label, RegisteredApp? App);

public sealed partial class DefaultAppRow(DefaultAppCategory category, IReadOnlyList<DefaultAppOption> options) : ObservableObject
{
    [ObservableProperty] private DefaultAppOption _selected = options[0];

    public DefaultAppCategory Category { get; } = category;

    public IReadOnlyList<DefaultAppOption> Options { get; } = options;

    public string Label => Category.Label;
}

/// <summary>Seção "Atalhos e padrões": fixar na barra de tarefas e no Iniciar e escolher os aplicativos padrão.</summary>
public sealed partial class PanelViewModel
{
    private IShellDefaults? _shell;

    public ObservableCollection<PinRow> PinRows { get; } = [];

    public ObservableCollection<DefaultAppRow> DefaultAppRows { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyShellCommand))]
    private bool _isShellBusy;

    [ObservableProperty] private string _shellSummary = "Procurando atalhos dos programas instalados…";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasShellMessage))]
    private string? _shellMessage;

    [ObservableProperty] private string _shellMessageKind = "ok";

    public bool HasShellMessage => ShellMessage is not null;

    public bool IsShell => SelectedSection.Key == "shell";

    [RelayCommand]
    private async Task LoadShellAsync()
    {
        _shell ??= Queue.IsDemo ? new Services.DemoData.SimulatedShellDefaults() : new ShellDefaultsService();
        IsShellBusy = true;
        try
        {
            var (shortcuts, apps) = await Task.Run(() => (_shell.FindShortcuts(), _shell.RegisteredApps())).ConfigureAwait(true);
            PinRows.Clear();
            foreach (var s in shortcuts)
            {
                var row = new PinRow(s);
                row.PropertyChanged += (_, _) => UpdateShellSummary();
                PinRows.Add(row);
            }

            DefaultAppRows.Clear();
            foreach (var category in ShellDefaultsRules.Categories)
            {
                var options = new List<DefaultAppOption> { new("Não alterar", null) };
                options.AddRange(ShellDefaultsRules.Candidates(category, apps).Select(static a => new DefaultAppOption(a.Name, a)));
                var row = new DefaultAppRow(category, options);
                row.PropertyChanged += (_, _) => UpdateShellSummary();
                DefaultAppRows.Add(row);
            }

            UpdateShellSummary();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            ShellMessageKind = "error";
            ShellMessage = ex.Message;
        }
        finally
        {
            IsShellBusy = false;
        }
    }

    private void UpdateShellSummary()
    {
        var taskbar = PinRows.Count(static r => r.Taskbar);
        var start = PinRows.Count(static r => r.Start);
        var defaults = DefaultAppRows.Count(static r => r.Selected.App is not null);
        ShellSummary = PinRows.Count == 0
            ? "Nenhum atalho de programa encontrado no Menu Iniciar"
            : Plural.Count(PinRows.Count, "programa", "programas") + $" · {taskbar} na barra de tarefas · {start} no Iniciar · " + Plural.Count(defaults, "padrão escolhido", "padrões escolhidos", "nenhum padrão escolhido");
        if (taskbar > ShellDefaultsRules.MaxTaskbarPins)
        {
            ShellMessageKind = "warn";
            ShellMessage = $"A barra de tarefas recebe no máximo {ShellDefaultsRules.MaxTaskbarPins} atalhos; os demais serão ignorados";
        }
        else if (ShellMessageKind == "warn")
        {
            ShellMessage = null;
        }

        ApplyShellCommand.NotifyCanExecuteChanged();
    }

    private bool CanApplyShell() => !IsShellBusy && (PinRows.Any(static r => r.Taskbar || r.Start) || DefaultAppRows.Any(static r => r.Selected.App is not null));

    [RelayCommand(CanExecute = nameof(CanApplyShell))]
    private async Task ApplyShellAsync()
    {
        var taskbar = PinRows.Where(static r => r.Taskbar).Select(static r => r.Shortcut.LinkPath).ToList();
        var start = PinRows.Where(static r => r.Start).Select(static r => r.Shortcut.LinkPath).ToList();
        var defaults = DefaultAppRows.Where(static r => r.Selected.App is not null).Select(static r => new DefaultAppChoice(r.Category, r.Selected.App!)).ToList();
        if (!Confirm("Gravar os atalhos fixados e os aplicativos padrão?\n\nValem no próximo logon (saia e entre de novo, ou reinicie). "
            + "Os fixados escolhidos substituem os da barra de tarefas."))
        {
            return;
        }

        IsShellBusy = true;
        try
        {
            await Queue.EnsureRestorePointAsync("fixar atalhos e escolher padrões").ConfigureAwait(true);
            var results = await Task.Run(() => _shell!.Apply(taskbar, start, defaults)).ConfigureAwait(true);
            var failed = results.Where(static r => !r.Succeeded).ToList();
            if (failed.Count > 0)
            {
                ShellMessageKind = "error";
                ShellMessage = string.Join(Environment.NewLine, failed.Select(static f => f.Message));
            }
            else
            {
                ShellMessage = null;
                Toast("Atalhos e padrões", Queue.IsDemo ? "Simulado: nada foi alterado" : "Gravados. Valem no próximo logon");
            }
        }
        finally
        {
            IsShellBusy = false;
        }
    }
}
