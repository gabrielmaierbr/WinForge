using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinForge.Application.Drivers;
using WinForge.Application.Verification;
using WinForge.Core.Deployment;
using WinForge.Core.Drivers;
using WinForge.SetupCenter.Services;
using WinForge.Windows.Drivers;
using WinForge.Windows.Recovery;
using Wpf.Ui.Controls;
using WinForge.Core.Text;

namespace WinForge.SetupCenter.ViewModels;

/// <summary>Ajuste conferido. <see cref="Kind"/>: ok, warn, error.</summary>
public sealed record SettingCheckRow(string Label, string StatusText, string Kind, string Details, IReadOnlyList<ExpectedValue>? Pending = null)
{
    public bool HasDetails => Details.Length > 0;

    public bool CanApply => Pending is { Count: > 0 };
}

/// <summary>Dispositivo com problema. <see cref="Kind"/> da cobertura: ok, muted, warn.</summary>
public sealed record ProblemDeviceRow(ProblemDevice Device, string Name, string Detail, string Coverage, string Kind);

/// <summary>
/// Conferência do que a ISO aplicou (somente leitura), dispositivos sem driver e ponto de restauração.
/// </summary>
public sealed partial class PanelViewModel
{
    private ExpectedSettingsManifest? _expected;
    private string? _coverageText;
    private string? _coverageFolder;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RecheckCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplyCheckCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplyAllPendingCommand))]
    private bool _isChecking;

    [ObservableProperty]
    private string _checksSummary = "Conferindo…";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ScanDevicesCommand))]
    private bool _isScanningDevices;

    [ObservableProperty]
    private string _devicesSummary = "Procurando dispositivos com problema…";

    public ObservableCollection<SettingCheckRow> Checks { get; } = [];

    public ObservableCollection<ProblemDeviceRow> ProblemDevices { get; } = [];

    public bool HasProblemDevices => ProblemDevices.Count > 0;

    public RestorePointGuard RestorePoint => Queue.RestorePoint;

    public bool IsChecks => SelectedSection.Key == "checks";

    private async Task LoadChecksAsync()
    {
        try
        {
            _expected = Queue.IsDemo
                ? DemoData.ExpectedSettings
                : Queue.DeploymentRoot is { } root ? await AppliedSettingsChecker.ReadAsync(root, CancellationToken.None).ConfigureAwait(true) : null;
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message);
            _expected = null;
        }

        if (_expected is null || _expected.Values.Count == 0)
        {
            return;
        }

        Sections.Insert(1, new PanelSection("checks", "Conferência", SymbolRegular.CheckmarkCircle24));
        await RecheckAsync().ConfigureAwait(true);
    }

    [RelayCommand(CanExecute = nameof(CanRecheck))]
    private async Task RecheckAsync()
    {
        if (_expected is null)
        {
            return;
        }

        IsChecking = true;
        try
        {
            IRegistryReader reader = Queue.IsDemo ? new DemoData.SimulatedRegistry() : new WindowsRegistryReader();
            var expected = _expected;
            var results = await Task.Run(() => AppliedSettingsChecker.Check(expected, reader)).ConfigureAwait(true);
            Checks.Clear();
            foreach (var r in results.OrderBy(static r => r.Status == CheckStatus.Applied ? 1 : 0).ThenBy(static r => r.Label, StringComparer.CurrentCulture))
            {
                var (text, kind) = r.Status switch
                {
                    CheckStatus.Applied => ("Aplicado", "ok"),
                    CheckStatus.Partial => ($"Em parte ({r.Total - r.Problems.Count} de {r.Total})", "warn"),
                    CheckStatus.Unverifiable => ("Não dá para conferir", "muted"),
                    _ => ("Não aplicado", "error"),
                };
                Checks.Add(new SettingCheckRow(r.Label, text, kind, string.Join(Environment.NewLine, r.Problems), r.Pending ?? []));
            }

            var applied = results.Count(static r => r.Status == CheckStatus.Applied);
            ChecksSummary = applied == results.Count
                ? $"Todos os {results.Count} ajustes escolhidos no Studio estão gravados"
                : $"{applied} de {results.Count} ajustes estão gravados";
            OnPropertyChanged(nameof(HasPendingChecks));
            ApplyAllPendingCommand.NotifyCanExecuteChanged();
        }
        finally
        {
            IsChecking = false;
        }
    }

    private bool CanRecheck() => !IsChecking;

    public bool HasPendingChecks => Checks.Any(static c => c.CanApply);

    /// <summary>Grava os valores que faltaram de um ajuste e confere de novo.</summary>
    [RelayCommand(CanExecute = nameof(CanRecheck))]
    private Task ApplyCheckAsync(SettingCheckRow? row) =>
        row is null ? Task.CompletedTask : ApplyValuesAsync(row.Pending ?? []);

    [RelayCommand(CanExecute = nameof(CanApplyAllPending))]
    private Task ApplyAllPendingAsync() =>
        ApplyValuesAsync([.. Checks.SelectMany(static c => c.Pending ?? [])]);

    private bool CanApplyAllPending() => !IsChecking && HasPendingChecks;

    private async Task ApplyValuesAsync(IReadOnlyList<ExpectedValue> values)
    {
        if (values.Count == 0)
        {
            return;
        }

        IsChecking = true;
        var failed = new List<string>();
        try
        {
            if (Queue.IsDemo)
            {
                await Task.Delay(300).ConfigureAwait(true);
            }
            else
            {
                var writer = new WindowsRegistryWriter();
                await Task.Run(() =>
                {
                    foreach (var v in values)
                    {
                        try
                        {
                            writer.Write(v);
                        }
                        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException or FormatException or OverflowException)
                        {
                            failed.Add($@"{v.Key}\{v.Name}:{ex.Message}");
                        }
                    }
                }).ConfigureAwait(true);
            }
        }
        finally
        {
            IsChecking = false;
        }

        await RecheckAsync().ConfigureAwait(true);
        if (failed.Count > 0)
        {
            ChecksSummary += " · " + Plural.Count(failed.Count, "valor não pôde ser gravado", "valores não puderam ser gravados");
        }
    }

    [RelayCommand(CanExecute = nameof(CanScanDevices))]
    private async Task ScanDevicesAsync()
    {
        IsScanningDevices = true;
        DevicesSummary = "Procurando dispositivos com problema…";
        try
        {
            var devices = Queue.IsDemo ? DemoData.ProblemDevices : await ProblemDeviceService.ListAsync(CancellationToken.None).ConfigureAwait(true);
            await FillDevicesAsync(devices).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is InvalidOperationException or TimeoutException or System.Text.Json.JsonException or System.ComponentModel.Win32Exception)
        {
            DevicesSummary = "Não foi possível listar: " + ex.Message;
        }
        finally
        {
            IsScanningDevices = false;
        }
    }

    private bool CanScanDevices() => !IsScanningDevices;

    /// <summary>Recalcula a cobertura quando o backup escolhido muda.</summary>
    private Task RefreshCoverageAsync() =>
        FillDevicesAsync([.. ProblemDevices.Select(static r => r.Device)]);

    private async Task FillDevicesAsync(IReadOnlyList<ProblemDevice> devices)
    {
        if (_driversRoot != _coverageFolder)
        {
            _coverageFolder = _driversRoot;
            try
            {
                _coverageText = _driversRoot is null ? null : await DriverCoverage.ReadInfTextAsync(_driversRoot, CancellationToken.None).ConfigureAwait(true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                System.Diagnostics.Debug.WriteLine(ex.Message);
                _coverageText = null;
            }
        }

        ProblemDevices.Clear();
        foreach (var d in devices)
        {
            var detail = d.ClassName.Length > 0 ? $"{d.ProblemText} · {d.ClassName}" : d.ProblemText;
            var (coverage, kind) = _coverageText is null
                ? (string.Empty, "muted")
                : DriverCoverage.Covers(_coverageText, d) ? ("Está no backup", "ok") : ("Não está no backup", "warn");
            ProblemDevices.Add(new ProblemDeviceRow(d, d.Name, detail, coverage, kind));
        }

        var missing = devices.Count(static d => d.MissingDriver);
        DevicesSummary = devices.Count == 0
            ? "Nenhum dispositivo com problema"
            : Plural.Count(devices.Count, "dispositivo com problema", "dispositivos com problema") + (missing > 0 ? $", {missing} sem driver" : string.Empty)
              + (_coverageText is null ? string.Empty : $" · {ProblemDevices.Count(static r => r.Kind == "ok")} no backup escolhido");
        OnPropertyChanged(nameof(HasProblemDevices));
    }

    [RelayCommand]
    private Task EnableProtectionAsync() => RestorePoint.EnableProtectionAsync();
}
