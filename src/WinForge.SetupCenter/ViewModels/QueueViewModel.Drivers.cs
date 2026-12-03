using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinForge.Application.Drivers;
using WinForge.Core.Deployment;
using WinForge.Core.Drivers;
using WinForge.SetupCenter.Services;
using WinForge.Windows.Drivers;

namespace WinForge.SetupCenter.ViewModels;

/// <summary>
/// Entre os runtimes e os programas, oferece restaurar os drivers do backup que veio na ISO (ADR-0009/0019).
/// A pergunta aparece uma vez por implantação; a decisão fica em <c>State\drivers-offer.done</c>.
/// A restauração também continua disponível depois, na seção Drivers do painel.
/// </summary>
public sealed partial class QueueViewModel
{
    private const string OfferMarker = "drivers-offer.done";
    private TaskCompletionSource<bool>? _offer;
    private DriverBackupManifest? _offeredBackup;
    private string? _offeredRoot;

    [ObservableProperty]
    private bool _isDriverOfferVisible;

    /// <summary>Backup escolhido na oferta (pré-selecionado: o deste computador).</summary>
    [ObservableProperty]
    private DriverBackupEntry? _selectedOfferBackup;

    public ObservableCollection<DriverBackupEntry> OfferBackups { get; } = [];

    public bool HasManyOfferBackups => OfferBackups.Count > 1;

    [ObservableProperty]
    private string _driverOfferText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSameModel))]
    private bool _isOtherModel;

    public bool IsSameModel => !IsOtherModel;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RestoreOfferedDriversCommand))]
    private bool _confirmOtherModel;

    private bool RuntimesDone() =>
        _queue is not null
        && Manifest is not null
        && Manifest.Packages.Where(static p => p.Stage == InstallStage.Runtime)
            .All(p => _queue.State.Packages.First(r => r.Id == p.Id).Status is PackageStatus.Succeeded or PackageStatus.RebootPending or PackageStatus.Skipped);

    private async Task OfferDriversAsync()
    {
        if (DeploymentRoot is null)
        {
            return;
        }

        var drivers = Path.Combine(DeploymentRoot, "Drivers");
        var marker = Path.Combine(DeploymentRoot, "State", OfferMarker);
        if (File.Exists(marker) || !Directory.Exists(drivers))
        {
            return;
        }

        IReadOnlyList<DriverBackupEntry> found;
        try
        {
            found = await DriverBackupFiles.FindAsync(drivers, CancellationToken.None).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            LogText += $"{DateTime.Now:HH:mm:ss}  ! Backup de drivers ilegível: {ex.Message}{Environment.NewLine}";
            return;
        }

        if (found.Count == 0)
        {
            return;
        }

        OfferBackups.Clear();
        foreach (var entry in found)
        {
            OfferBackups.Add(entry);
        }

        OnPropertyChanged(nameof(HasManyOfferBackups));
        var (manufacturer, model) = ComputerModel.Read();
        SelectedOfferBackup = found[DriverModelMatch.Pick(found, manufacturer, model)];
        CurrentName = null;
        Subtitle = "Os runtimes foram instalados. Deseja restaurar os drivers do backup antes dos programas?";
        _offer = new TaskCompletionSource<bool>();
        IsDriverOfferVisible = true;
        RestoreOfferedDriversCommand.NotifyCanExecuteChanged();

        var restore = await _offer.Task.ConfigureAwait(true);
        IsDriverOfferVisible = false;
        _offer = null;
        if (restore)
        {
            await RestoreAsync().ConfigureAwait(true);
        }
        else
        {
            LogText += $"{DateTime.Now:HH:mm:ss}  – Restauração de drivers pulada{Environment.NewLine}";
        }

        Directory.CreateDirectory(Path.GetDirectoryName(marker)!);
        await File.WriteAllTextAsync(marker, restore ? "restaurado" : "pulado").ConfigureAwait(true);
        Subtitle = "Instalando os aplicativos selecionados.";
    }

    private async Task RestoreAsync()
    {
        if (_offeredBackup is null || _offeredRoot is null)
        {
            return;
        }

        await EnsureRestorePointAsync("restaurar drivers").ConfigureAwait(true);
        CurrentName = "Drivers do backup";
        IDriverInstaller installer = options.Demo ? new DemoData.SimulatedDriverInstaller() : new PnputilDriverInstaller();
        var progress = new Progress<DriverRestoreResult>(r =>
        {
            var device = _offeredBackup.Packages.FirstOrDefault(p => p.PublishedName == r.PublishedName)?.Devices;
            var name = device is { Count: > 0 } ? device[0] : r.PublishedName;
            var mark = r.Status is DriverRestoreStatus.Installed or DriverRestoreStatus.RebootRequired or DriverRestoreStatus.NotNeeded ? "✓" : "✗";
            LogText += $"{DateTime.Now:HH:mm:ss}  {mark} Driver {name}: {DriverRestoreService.StatusLabel(r.Status)}{Environment.NewLine}";
        });
        DriverResults = await DriverRestoreService.RestoreAsync(_offeredRoot, _offeredBackup, installer, progress, CancellationToken.None).ConfigureAwait(true);
        CurrentName = null;
    }

    partial void OnSelectedOfferBackupChanged(DriverBackupEntry? value)
    {
        _offeredBackup = value?.Manifest;
        _offeredRoot = value?.Folder;
        if (value is null)
        {
            return;
        }

        var (manufacturer, model) = ComputerModel.Read();
        IsOtherModel = !DriverModelMatch.SameComputer(value.Manifest, manufacturer, model);
        ConfirmOtherModel = false;
        DriverOfferText = value.Label;
        RestoreOfferedDriversCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Resultado da restauração feita na fila (vai para o relatório).</summary>
    public IReadOnlyList<DriverRestoreResult>? DriverResults { get; private set; }

    private bool CanRestoreOffered() => _offer is not null && (!IsOtherModel || ConfirmOtherModel);

    [RelayCommand(CanExecute = nameof(CanRestoreOffered))]
    private void RestoreOfferedDrivers() => _offer?.TrySetResult(true);

    [RelayCommand]
    private void SkipDrivers() => _offer?.TrySetResult(false);
}
