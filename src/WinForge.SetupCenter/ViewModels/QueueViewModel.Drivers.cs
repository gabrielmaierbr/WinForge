using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinForge.Application.Drivers;
using WinForge.Core.Deployment;
using WinForge.Core.Drivers;
using WinForge.Core.Text;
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
        DriverResults = await RunDriverRestoreAsync(_offeredRoot, _offeredBackup, only: null).ConfigureAwait(true);
        SaveDeferredDrivers(_offeredRoot, DriverResults);
    }

    /// <summary>Dispositivos com problema agora; nulo se a consulta falhar (aí instala tudo, como antes).</summary>
    internal static async Task<IReadOnlyList<ProblemDevice>?> ListProblemDevicesAsync()
    {
        try
        {
            return await WinForge.Windows.Drivers.ProblemDeviceService.ListAsync(CancellationToken.None).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or TimeoutException or System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }

    private async Task<IReadOnlyList<DriverRestoreResult>> RunDriverRestoreAsync(string root, DriverBackupManifest backup, IReadOnlyCollection<string>? only)
    {
        IDriverInstaller installer = options.Demo ? new DemoData.SimulatedDriverInstaller() : new PnputilDriverInstaller();
        var dispatcher = System.Windows.Application.Current.Dispatcher;
        var progress = new Progress<DriverRestoreResult>(r =>
        {
            var mark = r.Status is DriverRestoreStatus.Installed or DriverRestoreStatus.RebootRequired or DriverRestoreStatus.NotNeeded ? "✓"
                : r.Status == DriverRestoreStatus.Deferred ? "…" : "✗";
            LogText += $"{DateTime.Now:HH:mm:ss}  {mark} Driver {r.Name ?? r.PublishedName}: {DriverRestoreService.StatusLabel(r.Status)}{Environment.NewLine}";
        });
        try
        {
            var problems = options.Demo ? null : await ListProblemDevicesAsync().ConfigureAwait(true);
            return await DriverRestoreService.RestoreAsync(root, backup, installer, progress, CancellationToken.None,
                starting: p => dispatcher.Invoke(() => CurrentName = $"Driver: {DriverRestoreService.DisplayName(p)}"),
                only: only, problemDevices: problems).ConfigureAwait(true);
        }
        finally
        {
            CurrentName = null;
        }
    }

    private string? DeferredDriversPath => DeploymentRoot is null ? null : Path.Combine(DeploymentRoot, "State", DeferredDrivers.FileName);

    /// <summary>Drivers que ficaram para depois do reinício: a tarefa de logon fica até eles serem tentados de novo.</summary>
    private void SaveDeferredDrivers(string root, IReadOnlyList<DriverRestoreResult> results)
    {
        var names = results.Where(static r => r.Status == DriverRestoreStatus.Deferred).Select(static r => r.PublishedName).ToList();
        if (names.Count == 0 || DeferredDriversPath is not { } path || options.Demo)
        {
            return;
        }

        DeferredDrivers.Save(path, new DeferredDrivers(root, names, DateTime.UtcNow));
        LogText += $"{DateTime.Now:HH:mm:ss}  … {Plural.Count(names.Count, "driver ficou", "drivers ficaram")} para depois do reinício; o Setup Center tenta de novo ao entrar.{Environment.NewLine}";
    }

    /// <summary>Depois de reiniciar: tenta de novo os drivers pendentes do backup (uma vez) e libera o fim da implantação.</summary>
    private async Task RetryDeferredDriversAsync()
    {
        if (DeferredDriversPath is not { } path || DeferredDrivers.Load(path) is not { } pending)
        {
            return;
        }

        if (!DeferredDrivers.RebootedSince(pending.SavedUtc))
        {
            LogText += $"{DateTime.Now:HH:mm:ss}  … Drivers pendentes esperam o reinício do computador.{Environment.NewLine}";
            return;
        }

        File.Delete(path);
        try
        {
            var found = await DriverBackupFiles.FindAsync(pending.Folder, CancellationToken.None).ConfigureAwait(true);
            var entry = found.FirstOrDefault(e => string.Equals(e.Folder, pending.Folder, StringComparison.OrdinalIgnoreCase)) ?? (found.Count > 0 ? found[0] : null);
            if (entry is null)
            {
                return;
            }

            Title = "Drivers pendentes";
            Subtitle = "Instalando os drivers que ficaram para depois do reinício.";
            var results = await RunDriverRestoreAsync(entry.Folder, entry.Manifest, pending.Names).ConfigureAwait(true);
            DriverResults = [.. (DriverResults ?? []).Where(r => !pending.Names.Contains(r.PublishedName, StringComparer.OrdinalIgnoreCase)), .. results];
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            LogText += $"{DateTime.Now:HH:mm:ss}  ! Drivers pendentes: {ex.Message}{Environment.NewLine}";
        }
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
