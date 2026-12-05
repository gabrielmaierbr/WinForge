using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinForge.Application.Deployment;
using WinForge.Application.Network;
using WinForge.Core.Diagnostics;
using WinForge.Core.Network;
using WinForge.Windows.Network;
using WinForge.Core.Text;

namespace WinForge.SetupCenter.ViewModels;

/// <summary>Windows Update (consulta), limpeza dos instaladores e perfis de configuração.</summary>
public sealed partial class PanelViewModel
{
    private IWindowsUpdate? _windowsUpdate;
    private IReadOnlyList<CleanupItem> _cleanup = [];

    public ObservableCollection<PendingUpdate> PendingUpdates { get; } = [];

    public ObservableCollection<ProfilePrinter> ProfilePrinters { get; } = [];

    public ObservableCollection<ProfileDrive> ProfileDrives { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ScanUpdatesCommand), nameof(InstallUpdatesCommand))]
    [NotifyPropertyChangedFor(nameof(IsUpdatesBusy))]
    private bool _isScanningUpdates;

    [ObservableProperty] private string _updatesText = "Pendentes: clique em Procurar para consultar";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUpdatesMessage))]
    private string? _updatesMessage;

    [ObservableProperty] private string _updatesMessageKind = "ok";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CleanInstallersCommand))]
    private string _cleanupText = "Nenhum instalador para apagar";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProfileMessage))]
    private string? _profileMessage;

    [ObservableProperty] private string _profileMessageKind = "ok";

    public bool HasUpdatesMessage => UpdatesMessage is not null;

    public bool HasProfileMessage => ProfileMessage is not null;

    public bool HasProfileItems => ProfilePrinters.Count > 0 || ProfileDrives.Count > 0;

    [RelayCommand(CanExecute = nameof(CanScanUpdates))]
    private async Task ScanUpdatesAsync()
    {
        _windowsUpdate ??= CreateWindowsUpdate();
        IsScanningUpdates = true;
        UpdatesText = "Procurando atualizações… pode levar alguns minutos";
        try
        {
            var scan = await _windowsUpdate.ScanAsync(CancellationToken.None).ConfigureAwait(true);
            PendingUpdates.Clear();
            foreach (var u in scan.Updates)
            {
                PendingUpdates.Add(u);
            }

            var count = Plural.Count(scan.Updates.Count, "atualização disponível", "atualizações disponíveis", "Nenhuma atualização disponível");
            var last = scan.LastInstall is { } l ? $" · última instalada em {l.ToLocalTime():dd/MM/yyyy}" : string.Empty;
            UpdatesText = count + last + (scan.RebootRequired ? " · reinício pendente" : string.Empty);
            UpdatesMessage = null;
        }
        catch (Exception ex) when (ex is InvalidOperationException or TimeoutException or System.Text.Json.JsonException)
        {
            UpdatesText = "Não consultado";
            UpdatesMessageKind = "error";
            UpdatesMessage = ex.Message;
        }
        finally
        {
            IsScanningUpdates = false;
        }
    }

    private bool CanScanUpdates() => !IsScanningUpdates && !IsInstallingUpdates;

    /// <summary>Instalação pela tela oficial do Windows: o WinForge não força atualizações.</summary>
    [RelayCommand]
    private static void OpenWindowsUpdate() =>
        Process.Start(new ProcessStartInfo { FileName = "ms-settings:windowsupdate", UseShellExecute = true })?.Dispose();

    private void RefreshCleanup()
    {
        _cleanup = Queue.Manifest is { } m && Queue.State is { } s && Queue.DeploymentRoot is { } root
            ? InstallerCleanup.Plan(m, s, root)
            : [];
        CleanupText = _cleanup.Count == 0
            ? "Nenhum instalador para apagar"
            : Plural.Count(_cleanup.Count, "instalador já instalado ocupa", "instaladores já instalados ocupam") + " " + DiagnosticCatalog.FormatBytes(_cleanup.Sum(static c => c.Bytes));
    }

    private bool CanClean() => _cleanup.Count > 0;

    [RelayCommand(CanExecute = nameof(CanClean))]
    private void CleanInstallers()
    {
        if (!Confirm($"Apagar os instaladores dos aplicativos já instalados?\n\n{CleanupText}. Instaladores com falha, logs e o relatório ficam."))
        {
            return;
        }

        if (Queue.IsDemo)
        {
            Toast("Instaladores", "Simulado: nada foi apagado");
            return;
        }

        var (freed, failed) = InstallerCleanup.Execute(_cleanup);
        if (failed.Count > 0)
        {
            _snackbar.Show("Instaladores", $"Não foi possível apagar: {string.Join(", ", failed)}", Wpf.Ui.Controls.ControlAppearance.Danger,
                new Wpf.Ui.Controls.SymbolIcon(Wpf.Ui.Controls.SymbolRegular.ErrorCircle24), TimeSpan.FromSeconds(8));
        }
        else
        {
            Toast("Instaladores apagados", $"{DiagnosticCatalog.FormatBytes(freed)} liberados");
        }

        RefreshCleanup();
    }

    [RelayCommand]
    private async Task ExportProfileAsync()
    {
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Salvar perfil de configuração",
            Filter = "Perfil do WinForge (*.wfprofile.json)|*.wfprofile.json",
            FileName = "perfil" + SetupProfile.Extension,
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var dns = DnsManual ? new[] { DnsPrimary, DnsSecondary }.Where(static d => !string.IsNullOrWhiteSpace(d)).Select(static d => d.Trim()).ToList() : null;
        ProfileProxy? proxy = ProxyOn && int.TryParse(ProxyPort, NumberStyles.None, CultureInfo.InvariantCulture, out var port)
            ? new ProfileProxy(ProxyHost.Trim(), port, ProxyExceptions, ProxyBypassLocal, ProxySystem)
            : null;
        var minutes = new[] { MonitorAc, MonitorDc, SleepAc, SleepDc }.Select(ParseMinutes).ToArray();
        ProfilePower? power = SelectedPlan is { } plan && minutes.All(static m => m is not null)
            ? new ProfilePower(plan.Plan, minutes[0]!.Value, minutes[1]!.Value, minutes[2]!.Value, minutes[3]!.Value)
            : null;
        var printers = Printers.Where(static p => !p.IsConnection && p.Port.StartsWith("IP_", StringComparison.OrdinalIgnoreCase))
            .Select(static p => new ProfilePrinter(p.Name, p.Port[3..], p.Driver)).ToList();
        var drives = NetworkDrives.Select(static d => new ProfileDrive(d.Letter, d.Path, true)).ToList();
        var profile = new SetupProfile(SetupProfile.CurrentSchemaVersion, Path.GetFileNameWithoutExtension(dialog.FileName).Replace(".wfprofile", string.Empty, StringComparison.OrdinalIgnoreCase),
            dns, string.IsNullOrWhiteSpace(DomainName) ? null : DomainName.Trim(), proxy, power, printers, drives);

        try
        {
            await SetupProfileJson.SaveAsync(profile, dialog.FileName, CancellationToken.None).ConfigureAwait(true);
            Toast("Perfil salvo", Path.GetFileName(dialog.FileName));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ProfileMessageKind = "error";
            ProfileMessage = ex.Message;
        }
    }

    /// <summary>Importar só preenche os campos das telas; nada é aplicado sem clique.</summary>
    [RelayCommand]
    private async Task ImportProfileAsync()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Abrir perfil de configuração",
            Filter = "Perfil do WinForge (*.wfprofile.json)|*.wfprofile.json|JSON (*.json)|*.json",
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            var (profile, ignored) = await SetupProfileJson.LoadAsync(dialog.FileName, CancellationToken.None).ConfigureAwait(true);
            if (profile.DnsServers is { Count: > 0 } dns)
            {
                DnsManual = true;
                DnsPrimary = dns[0];
                DnsSecondary = dns.Count > 1 ? dns[1] : string.Empty;
            }

            if (profile.Domain is { } domain)
            {
                DomainName = domain;
            }

            if (profile.Proxy is { } proxy)
            {
                ProxyOn = true;
                ProxyHost = proxy.Host;
                ProxyPort = proxy.Port.ToString(CultureInfo.InvariantCulture);
                ProxyExceptions = proxy.Exceptions ?? string.Empty;
                ProxyBypassLocal = proxy.BypassLocal;
                ProxySystem = proxy.AlsoSystem;
            }

            if (profile.Power is { } power)
            {
                SelectedPlan = PlanOptions.FirstOrDefault(o => o.Plan == power.Plan) ?? SelectedPlan;
                MonitorAc = power.MonitorAc.ToString(CultureInfo.InvariantCulture);
                MonitorDc = power.MonitorDc.ToString(CultureInfo.InvariantCulture);
                SleepAc = power.SleepAc.ToString(CultureInfo.InvariantCulture);
                SleepDc = power.SleepDc.ToString(CultureInfo.InvariantCulture);
            }

            ProfilePrinters.Clear();
            foreach (var p in profile.Printers ?? [])
            {
                ProfilePrinters.Add(p);
            }

            ProfileDrives.Clear();
            foreach (var d in profile.Drives ?? [])
            {
                ProfileDrives.Add(d);
            }

            OnPropertyChanged(nameof(HasProfileItems));
            if (ignored.Count > 0)
            {
                ProfileMessageKind = "warn";
                ProfileMessage = "Itens ignorados por estarem inválidos: " + string.Join(", ", ignored);
            }
            else
            {
                ProfileMessage = null;
                Toast("Perfil carregado", "Confira as telas e aplique o que quiser");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException)
        {
            ProfileMessageKind = "error";
            ProfileMessage = "Perfil inválido: " + ex.Message;
        }
    }

    [RelayCommand(CanExecute = nameof(SharingIdle))]
    private async Task AddProfilePrinterAsync(ProfilePrinter? printer)
    {
        if (printer is null)
        {
            return;
        }

        if (!PrinterDrivers.Contains(printer.Driver, StringComparer.OrdinalIgnoreCase))
        {
            ShowPrinters($"O driver \"{printer.Driver}\" não está instalado neste computador.", "error");
            return;
        }

        IsSharingBusy = true;
        try
        {
            var r = await _printers!.AddIpAsync(printer.Name, printer.Address, printer.Driver, CancellationToken.None).ConfigureAwait(true);
            ShowPrinters(r.Message, r.Succeeded ? "ok" : "error");
            if (r.Succeeded)
            {
                ProfilePrinters.Remove(printer);
                OnPropertyChanged(nameof(HasProfileItems));
            }
        }
        finally
        {
            IsSharingBusy = false;
        }

        await ReloadPrintersAsync().ConfigureAwait(true);
    }

    [RelayCommand(CanExecute = nameof(SharingIdle))]
    private async Task AddProfileDriveAsync(ProfileDrive? drive)
    {
        if (drive is null)
        {
            return;
        }

        if (ShareInput.ValidateLetter(drive.Letter, DriveInfo.GetDrives().Select(static d => d.Name[..2]).Concat(NetworkDrives.Select(static d => d.Letter))) is { } error)
        {
            ShowDrives(error, "error");
            return;
        }

        IsSharingBusy = true;
        try
        {
            var r = await _drives!.MapAsync(drive.Letter, drive.Path, drive.Reconnect, null, null, CancellationToken.None).ConfigureAwait(true);
            ShowDrives(r.Message, r.Succeeded ? "ok" : "error");
            if (r.Succeeded)
            {
                ProfileDrives.Remove(drive);
                OnPropertyChanged(nameof(HasProfileItems));
            }
        }
        finally
        {
            IsSharingBusy = false;
        }

        ReloadDrives();
    }
}
