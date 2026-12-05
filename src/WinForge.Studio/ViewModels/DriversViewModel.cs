using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinForge.Application.Drivers;
using WinForge.Core.Drivers;
using WinForge.Core.Project;
using WinForge.Studio.Models;
using WinForge.Studio.Services;
using WinForge.Windows.Drivers;
using Wpf.Ui.Controls;
using WinForge.Core.Text;

namespace WinForge.Studio.ViewModels;

public sealed partial class DriverRowViewModel(DriverInfo info) : ObservableObject
{
    [ObservableProperty]
    private bool _isSelected = true;

    public DriverInfo Info { get; } = info;

    public string Name => Info.Devices.Count switch
    {
        0 => Info.PublishedName,
        1 => Info.Devices[0],
        _ => $"{Info.Devices[0]} (+{Info.Devices.Count - 1})",
    };

    public string Details => $"{DriverClassNames.Display(Info.ClassName)} · {Info.Provider} · versão {Info.Version}";
}

/// <summary>
/// Drivers (ADR-0009): backup dos drivers de terceiros deste computador e, opcionalmente,
/// um backup levado na ISO para o Setup Center oferecer a restauração (desmarcada).
/// Nenhum download; nada é instalado neste computador.
/// </summary>
public sealed partial class DriversViewModel : ObservableObject
{
    private readonly ProjectSession _session;
    private readonly IDialogService _dialogs;
    private readonly IToastService _toast;
    private DriverInventory? _inventory;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ListCommand), nameof(ExportCommand), nameof(ChooseBackupCommand))]
    private bool _isBusy;

    /// <summary>Listando os drivers (barra de progresso no card).</summary>
    [ObservableProperty]
    private bool _isListing;

    /// <summary>Exportando o backup (barra de progresso abaixo da pasta de destino).</summary>
    [ObservableProperty]
    private bool _isExporting;

    [ObservableProperty]
    private string? _inventorySummary;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DestinationWarning), nameof(HasDestinationWarning))]
    [NotifyCanExecuteChangedFor(nameof(ExportCommand))]
    private string? _destinationFolder;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanUseLastBackup))]
    private string? _lastBackupFolder;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatus))]
    private StatusMessage? _status;


    public DriversViewModel(ProjectSession session, IDialogService dialogs, IToastService toast)
    {
        ArgumentNullException.ThrowIfNull(session);
        _session = session;
        _dialogs = dialogs;
        _toast = toast;
        session.ProjectReplaced += (_, _) => _ = LoadAsync();
        _ = LoadAsync();
    }

    public ObservableCollection<DriverRowViewModel> Drivers { get; } = [];

    public bool HasDrivers => Drivers.Count > 0;

    public bool HasStatus => Status is not null;

    public ObservableCollection<IncludedBackupViewModel> IncludedBackups { get; } = [];

    public bool HasIncludedBackup => IncludedBackups.Count > 0;

    public bool CanUseLastBackup => LastBackupFolder is not null
        && !IncludedBackups.Any(b => string.Equals(b.Folder, LastBackupFolder, StringComparison.OrdinalIgnoreCase));

    public string SelectionText => $"{Drivers.Count(static d => d.IsSelected)} de {Drivers.Count} marcados";

    /// <summary>Backup no mesmo disco do Windows se perde ao formatar.</summary>
    public string? DestinationWarning =>
        DestinationFolder is not null
        && string.Equals(Path.GetPathRoot(DestinationFolder), Path.GetPathRoot(Environment.SystemDirectory), StringComparison.OrdinalIgnoreCase)
            ? "Esta pasta está no disco do Windows. Copie o backup para um pendrive ou outro disco antes de formatar."
            : null;

    public bool HasDestinationWarning => DestinationWarning is not null;

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task ListAsync()
    {
        IsBusy = true;
        IsListing = true;
        Status = null;
        try
        {
            _inventory = await DriverInventoryService.ListAsync(CancellationToken.None).ConfigureAwait(true);
            Drivers.Clear();
            foreach (var driver in _inventory.Drivers)
            {
                var row = new DriverRowViewModel(driver);
                row.PropertyChanged += (_, _) =>
                {
                    OnPropertyChanged(nameof(SelectionText));
                    ExportCommand.NotifyCanExecuteChanged();
                };
                Drivers.Add(row);
            }

            InventorySummary = $"{DriverModelMatch.DisplayName(_inventory.Manufacturer, _inventory.Model)} · Windows build {_inventory.WindowsBuild} · {Plural.Count(Drivers.Count, "driver de terceiros em uso", "drivers de terceiros em uso")}";
            OnPropertyChanged(nameof(HasDrivers));
            OnPropertyChanged(nameof(SelectionText));
        }
        catch (Exception ex) when (ex is InvalidOperationException or TimeoutException or System.Text.Json.JsonException or IOException)
        {
            Status = new StatusMessage("Não foi possível listar os drivers", ex.Message, InfoBarSeverity.Error);
        }
        finally
        {
            IsBusy = false;
            IsListing = false;
        }
    }

    [RelayCommand]
    private void SelectAll(string? value)
    {
        var select = value != "none";
        foreach (var row in Drivers)
        {
            row.IsSelected = select;
        }
    }

    [RelayCommand]
    private void ChooseDestination()
    {
        var folder = _dialogs.OpenFolder("Escolher onde salvar o backup dos drivers");
        if (folder is not null)
        {
            DestinationFolder = folder;
        }
    }

    [RelayCommand(CanExecute = nameof(CanExport))]
    private async Task ExportAsync()
    {
        if (_inventory is null || DestinationFolder is null)
        {
            return;
        }

        var selected = Drivers.Where(static d => d.IsSelected).Select(static d => d.Info.PublishedName).ToList();
        var target = Path.Combine(DestinationFolder, DriverBackupFiles.SuggestFolderName(_inventory.Model, DateTime.Now));
        IsBusy = true;
        IsExporting = true;
        Status = new StatusMessage("Fazendo o backup", "Confirme a permissão de administrador do Windows. Os drivers instalados não são alterados.", InfoBarSeverity.Informational);
        try
        {
            var exported = await DriverExportService.ExportAsync(target, selected, CancellationToken.None).ConfigureAwait(true);
            var manifest = await DriverBackupFiles.WriteManifestAsync(target, _inventory, exported, DateTime.UtcNow, CancellationToken.None).ConfigureAwait(true);
            LastBackupFolder = target;
            var failed = selected.Count - manifest.Packages.Count;
            if (failed > 0)
            {
                Status = new StatusMessage("Backup parcial", $"{failed} de {selected.Count} drivers não foram exportados. Os demais estão em {target}.", InfoBarSeverity.Warning);
            }
            else
            {
                Status = null;
                _toast.Success("Backup concluído", $"{Plural.Count(manifest.Packages.Count, "driver salvo", "drivers salvos")} em {target}.");
            }
        }
        catch (OperationCanceledException)
        {
            Status = new StatusMessage("Backup cancelado", "A permissão de administrador não foi concedida. Nada foi exportado.", InfoBarSeverity.Warning);
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or System.Text.Json.JsonException or ArgumentException)
        {
            Status = new StatusMessage("Não foi possível fazer o backup", ex.Message, InfoBarSeverity.Error);
        }
        finally
        {
            IsBusy = false;
            IsExporting = false;
        }
    }

    private bool CanExport() => !IsBusy && DestinationFolder is not null && Drivers.Any(static d => d.IsSelected);

    private bool CanRun() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task ChooseBackupAsync()
    {
        var folder = _dialogs.OpenFolder("Escolher um backup de drivers do WinForge (ou a pasta com vários)");
        if (folder is not null)
        {
            await IncludeAsync(folder).ConfigureAwait(true);
        }
    }

    [RelayCommand]
    private Task UseLastBackupAsync() => LastBackupFolder is null ? Task.CompletedTask : IncludeAsync(LastBackupFolder);

    [RelayCommand]
    private void RemoveBackup(IncludedBackupViewModel? backup)
    {
        if (backup is null)
        {
            return;
        }

        IncludedBackups.Remove(backup);
        Save();
    }

    private void Save()
    {
        var settings = DriversSettings.Of(IncludedBackups.Select(static b => b.Folder));
        _session.Update(p => p with { Drivers = settings });
        OnPropertyChanged(nameof(HasIncludedBackup));
        OnPropertyChanged(nameof(CanUseLastBackup));
    }

    /// <summary>Inclui o backup escolhido; se a pasta tiver vários backups (um por computador), inclui todos.</summary>
    private async Task IncludeAsync(string folder)
    {
        IsBusy = true;
        try
        {
            var found = await DriverBackupFiles.FindAsync(folder, CancellationToken.None).ConfigureAwait(true);
            if (found.Count == 0)
            {
                Status = new StatusMessage("Não é um backup válido", $"Nenhum {DriverBackupManifest.FileName} nesta pasta nem nas subpastas.", InfoBarSeverity.Error);
                return;
            }

            var added = new List<IncludedBackupViewModel>();
            var problems = new List<string>();
            foreach (var entry in found)
            {
                if (IncludedBackups.Any(b => string.Equals(b.Folder, entry.Folder, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                var check = await DriverBackupFiles.VerifyAsync(entry.Folder, CancellationToken.None).ConfigureAwait(true);
                if (!check.IsValid)
                {
                    problems.Add($"{Path.GetFileName(entry.Folder)}: {check.Problems[0]}");
                    continue;
                }

                var row = new IncludedBackupViewModel(entry.Folder);
                row.Show(check);
                IncludedBackups.Add(row);
                added.Add(row);
            }

            if (added.Count > 0)
            {
                Save();
            }

            Status = problems.Count > 0
                ? new StatusMessage("Backup com problemas", string.Join(Environment.NewLine, problems.Take(5)), InfoBarSeverity.Error)
                : null;
            if (added.Count == 1)
            {
                _toast.Success("Backup incluído na ISO", added[0].Summary ?? added[0].Folder);
            }
            else if (added.Count > 1)
            {
                _toast.Success("Backups incluídos na ISO", $"{added.Count} computadores.");
            }
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            Status = new StatusMessage("Não é um backup válido", ex.Message, InfoBarSeverity.Error);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task LoadAsync()
    {
        IncludedBackups.Clear();
        var folders = _session.Project.Drivers.Folders;
        foreach (var folder in folders)
        {
            IncludedBackups.Add(new IncludedBackupViewModel(folder));
        }

        OnPropertyChanged(nameof(HasIncludedBackup));
        OnPropertyChanged(nameof(CanUseLastBackup));
        foreach (var row in IncludedBackups.ToList())
        {
            try
            {
                row.Show(await DriverBackupFiles.VerifyAsync(row.Folder, CancellationToken.None).ConfigureAwait(true));
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
            {
                row.Problems = ex.Message;
            }
        }
    }
}

/// <summary>Um backup que vai na ISO.</summary>
public sealed partial class IncludedBackupViewModel(string folder) : ObservableObject
{
    [ObservableProperty]
    private string? _summary;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProblems))]
    private string? _problems;

    public string Folder { get; } = folder;

    public bool HasProblems => Problems is not null;

    public void Show(DriverBackupCheck check)
    {
        ArgumentNullException.ThrowIfNull(check);
        var m = check.Manifest;
        Summary = $"{DriverModelMatch.DisplayName(m.Manufacturer, m.Model)} · {Plural.Count(m.Packages.Count, "driver", "drivers")} · {check.TotalBytes / 1048576d:N0} MB · feito em {m.CreatedUtc.ToLocalTime():dd/MM/yyyy}";
        Problems = check.IsValid ? null : string.Join(Environment.NewLine, check.Problems.Take(5));
    }
}
