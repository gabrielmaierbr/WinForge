using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinForge.Application.Drivers;
using WinForge.Core.Diagnostics;
using WinForge.Core.Drivers;
using WinForge.SetupCenter.Services;
using WinForge.Windows.Drivers;
using Wpf.Ui.Controls;
using WinForge.Core.Text;

namespace WinForge.SetupCenter.ViewModels;

/// <summary>Resultado de um pacote restaurado. <see cref="Kind"/>: ok, warn, error, muted.</summary>
public sealed record DriverResultRow(DriverRestoreResult Result, string Name, string StatusText, string Kind);

/// <summary>
/// Card "Restaurar drivers deste backup" (ADR-0009): aparece só quando a ISO trouxe um backup,
/// começa desmarcado e, se o modelo for outro, exige uma segunda confirmação.
/// </summary>
public sealed partial class PanelViewModel
{
    private string? _driversRoot;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDriverBackup), nameof(DriverBackupText), nameof(IsSameComputer), nameof(IsOtherModel), nameof(ModelText))]
    [NotifyCanExecuteChangedFor(nameof(RestoreDriversCommand))]
    private DriverBackupManifest? _driverBackup;

    /// <summary>Backup escolhido entre os que vieram na ISO (pré-selecionado: o deste computador).</summary>
    [ObservableProperty]
    private DriverBackupEntry? _selectedDriverBackup;

    public ObservableCollection<DriverBackupEntry> DriverBackups { get; } = [];

    public bool HasManyDriverBackups => DriverBackups.Count > 1;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RestoreDriversCommand))]
    private bool _restoreDrivers;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RestoreDriversCommand))]
    private bool _confirmOtherModel;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RestoreDriversCommand))]
    [NotifyPropertyChangedFor(nameof(CanChangeDriverBackup))]
    private bool _isRestoring;

    public bool CanChangeDriverBackup => !IsRestoring;

    [ObservableProperty]
    private string? _restoreSummary;

    public bool HasDriverBackup => DriverBackup is not null;

    public ObservableCollection<DriverResultRow> DriverResults { get; } = [];

    public string DriverBackupText => DriverBackup is not { } m
        ? string.Empty
        : $"{DriverModelMatch.DisplayName(m.Manufacturer, m.Model)} · {Plural.Count(m.Packages.Count, "driver", "drivers")} · feito em {m.CreatedUtc.ToLocalTime():dd/MM/yyyy}";

    public string CurrentComputerText => DriverModelMatch.DisplayName(Text("hardware.manufacturer"), Text("hardware.model"));

    /// <summary>Nulo enquanto o diagnóstico não leu fabricante e modelo.</summary>
    public bool? IsSameComputer =>
        DriverBackup is { } m
        && Diagnostics?.Find("hardware.manufacturer") is { Status: ProbeStatus.Available } manufacturer
        && Diagnostics.Find("hardware.model") is { Status: ProbeStatus.Available } model
            ? DriverModelMatch.SameComputer(m, manufacturer.Value, model.Value)
            : null;

    public bool IsOtherModel => IsSameComputer == false;

    public string ModelText => IsSameComputer switch
    {
        true => "Os drivers são deste computador (mesmo fabricante e modelo).",
        false => "Atenção: estes drivers não são deste computador. Drivers de outro modelo podem não funcionar aqui.",
        null => "Conferindo o modelo deste computador…",
    };

    partial void OnSelectedDriverBackupChanged(DriverBackupEntry? value)
    {
        _driversRoot = value?.Folder;
        DriverBackup = value?.Manifest;
        ConfirmOtherModel = false;
        RestoreDrivers = false;
        DriverResults.Clear();
        RestoreSummary = null;
        if (ProblemDevices.Count > 0)
        {
            _ = RefreshCoverageAsync();
        }
    }

    private bool CanRestoreDrivers() =>
        HasDriverBackup && RestoreDrivers && !IsRestoring && IsSameComputer is not null && (IsSameComputer == true || ConfirmOtherModel);

    [RelayCommand(CanExecute = nameof(CanRestoreDrivers))]
    private async Task RestoreDriversAsync()
    {
        if (DriverBackup is null || _driversRoot is null)
        {
            return;
        }

        IsRestoring = true;
        await Queue.EnsureRestorePointAsync("restaurar drivers").ConfigureAwait(true);
        DriverResults.Clear();
        RestoreSummary = "Restaurando… cada pacote é conferido pelo SHA-256 antes de instalar.";
        try
        {
            IDriverInstaller installer = Queue.IsDemo ? new DemoData.SimulatedDriverInstaller() : new PnputilDriverInstaller();
            var progress = new Progress<DriverRestoreResult>(r => DriverResults.Add(Row(r)));
            var problems = Queue.IsDemo ? null : await QueueViewModel.ListProblemDevicesAsync().ConfigureAwait(true);
            var results = await DriverRestoreService.RestoreAsync(_driversRoot, DriverBackup, installer, progress, CancellationToken.None,
                problemDevices: problems).ConfigureAwait(true);

            var ok = results.Count(static r => r.Status is DriverRestoreStatus.Installed or DriverRestoreStatus.RebootRequired or DriverRestoreStatus.NotNeeded);
            var reboot = results.Any(static r => r.Status == DriverRestoreStatus.RebootRequired);
            RestoreSummary = $"{ok} de {results.Count} pacotes concluídos." + (reboot ? " Reinicie o computador para concluir." : string.Empty);
            if (ok == results.Count)
            {
                _snackbar.Show("Drivers restaurados", RestoreSummary, ControlAppearance.Secondary,
                    new SymbolIcon(SymbolRegular.CheckmarkCircle24) { Filled = true }, TimeSpan.FromSeconds(4));
            }
        }
        finally
        {
            IsRestoring = false;
            RestoreDrivers = false;
        }
    }

    private async Task LoadDriverBackupAsync()
    {
        var root = Queue.DeploymentRoot;
        if (root is null)
        {
            return;
        }

        var drivers = Path.Combine(root, "Drivers");
        try
        {
            if (Queue.IsDemo && !Directory.Exists(drivers))
            {
                await DemoData.CreateDriverBackupAsync(drivers).ConfigureAwait(true);
            }

            var found = await DriverBackupFiles.FindAsync(drivers, CancellationToken.None).ConfigureAwait(true);
            if (found.Count == 0)
            {
                return;
            }

            foreach (var entry in found)
            {
                DriverBackups.Add(entry);
            }

            OnPropertyChanged(nameof(HasManyDriverBackups));
            var (manufacturer, model) = ComputerModel.Read();
            SelectedDriverBackup = found[DriverModelMatch.Pick(found, manufacturer, model)];
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            // Backup ilegível: o card não aparece; o restante do painel segue normal.
            System.Diagnostics.Debug.WriteLine(ex.Message);
        }
    }

    private DriverResultRow Row(DriverRestoreResult r)
    {
        var devices = DriverBackup?.Packages.FirstOrDefault(p => p.PublishedName == r.PublishedName)?.Devices;
        var device = devices is { Count: > 0 } ? devices[0] : null;
        var kind = r.Status switch
        {
            DriverRestoreStatus.Installed => "ok",
            DriverRestoreStatus.RebootRequired => "warn",
            DriverRestoreStatus.NotNeeded => "muted",
            DriverRestoreStatus.Deferred => "warn",
            _ => "error",
        };
        var text = DriverRestoreService.StatusLabel(r.Status) + (r.Message is { Length: > 0 } m ? $" — {m}" : string.Empty);
        return new DriverResultRow(r, r.Name ?? device ?? r.PublishedName, text, kind);
    }
}
