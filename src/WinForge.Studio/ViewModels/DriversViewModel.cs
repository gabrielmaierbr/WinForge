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

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasIncludedBackup), nameof(CanUseLastBackup))]
    private string? _includedBackup;

    [ObservableProperty]
    private string? _includedSummary;

    [ObservableProperty]
    private string? _includedProblems;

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

    public bool HasIncludedBackup => IncludedBackup is not null;

    public bool CanUseLastBackup => LastBackupFolder is not null && !string.Equals(LastBackupFolder, IncludedBackup, StringComparison.OrdinalIgnoreCase);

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

            InventorySummary = $"{DriverModelMatch.DisplayName(_inventory.Manufacturer, _inventory.Model)} · Windows build {_inventory.WindowsBuild} · {Drivers.Count} drivers de terceiros em uso";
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
                _toast.Success("Backup concluído", $"{manifest.Packages.Count} drivers salvos em {target}.");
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
        var folder = _dialogs.OpenFolder("Escolher a pasta de um backup de drivers do WinForge");
        if (folder is not null)
        {
            await IncludeAsync(folder).ConfigureAwait(true);
        }
    }

    [RelayCommand]
    private Task UseLastBackupAsync() => LastBackupFolder is null ? Task.CompletedTask : IncludeAsync(LastBackupFolder);

    [RelayCommand]
    private void RemoveBackup()
    {
        _session.Update(static p => p with { Drivers = DriversSettings.None });
        IncludedBackup = null;
        IncludedSummary = null;
        IncludedProblems = null;
    }

    private async Task IncludeAsync(string folder)
    {
        IsBusy = true;
        try
        {
            var check = await DriverBackupFiles.VerifyAsync(folder, CancellationToken.None).ConfigureAwait(true);
            if (!check.IsValid)
            {
                Status = new StatusMessage("Backup com problemas", string.Join(Environment.NewLine, check.Problems.Take(5)), InfoBarSeverity.Error);
                return;
            }

            _session.Update(p => p with { Drivers = new DriversSettings(folder) });
            Show(folder, check);
            Status = null;
            _toast.Success("Backup incluído na ISO", $"{check.Manifest.Packages.Count} drivers de {check.Manifest.Model}.");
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
        var folder = _session.Project.Drivers.BackupFolder;
        IncludedBackup = folder;
        IncludedSummary = null;
        IncludedProblems = null;
        if (folder is null)
        {
            return;
        }

        try
        {
            var check = await DriverBackupFiles.VerifyAsync(folder, CancellationToken.None).ConfigureAwait(true);
            Show(folder, check);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            IncludedProblems = ex.Message;
        }
    }

    private void Show(string folder, DriverBackupCheck check)
    {
        IncludedBackup = folder;
        var m = check.Manifest;
        IncludedSummary = $"{DriverModelMatch.DisplayName(m.Manufacturer, m.Model)} · {m.Packages.Count} drivers · {check.TotalBytes / 1048576d:N0} MB · feito em {m.CreatedUtc.ToLocalTime():dd/MM/yyyy}";
        IncludedProblems = check.IsValid ? null : string.Join(Environment.NewLine, check.Problems.Take(5));
    }
}
