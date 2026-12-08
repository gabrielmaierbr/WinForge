using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinForge.Application.Diagnostics;
using WinForge.Core.Deployment;
using WinForge.Core.Diagnostics;
using WinForge.Windows.Diagnostics;
using Wpf.Ui;
using Wpf.Ui.Controls;

namespace WinForge.SetupCenter.ViewModels;

public sealed record PanelSection(string Key, string Title, SymbolRegular Symbol);

/// <summary>Linha do diagnóstico. <see cref="Kind"/>: ok, warn, muted, error (cores na tela).</summary>
public sealed record DiagnosticRow(string Label, string Text, string Kind);

public sealed record DiagnosticGroupView(string Title, SymbolRegular Symbol, IReadOnlyList<DiagnosticRow> Rows);

public sealed record BitLockerRow(string Drive, string Type, string Status, string Protection, string Method);

/// <summary>
/// Painel opcional após a fila (docs/05): visão geral, aplicativos, diagnóstico e BitLocker somente leitura,
/// relatório local. Nada aqui altera o Windows; "Pular configurações / Finalizar" está sempre disponível.
/// </summary>
public sealed partial class PanelViewModel : ObservableObject
{
    private readonly ISnackbarService _snackbar;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOverview), nameof(IsApps), nameof(IsDiagnostics), nameof(IsBitLocker), nameof(IsReport), nameof(IsDrivers), nameof(IsNetwork), nameof(IsDomain), nameof(IsSystem), nameof(IsUsers), nameof(IsSharing), nameof(IsChecks), nameof(IsData), nameof(IsUpdates), nameof(IsShell), nameof(IsHealth), nameof(IsCleanup))]
    private PanelSection _selectedSection;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand), nameof(ExportReportCommand))]
    private bool _isCollecting;

    [ObservableProperty]
    private DiagnosticsSnapshot? _diagnostics;

    [ObservableProperty]
    private string _collectedText = "Coletando informações do computador…";

    [ObservableProperty]
    private bool _hideIdentifiers = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasReport))]
    private string? _lastReportPath;

    public PanelViewModel(QueueViewModel queue, ISnackbarService snackbar)
    {
        ArgumentNullException.ThrowIfNull(queue);
        Queue = queue;
        _snackbar = snackbar;
        _selectedSection = Sections[0];
        UpdateApps();
    }

    public QueueViewModel Queue { get; }

    /// <summary>Voltar à fila para repetir ou ignorar um aplicativo com falha.</summary>
    public event EventHandler? BackToQueueRequested;

    public ObservableCollection<PanelSection> Sections { get; } =
    [
        // Ordem do roteiro de entrega: drivers e atualizações primeiro, depois programas e dados,
        // configurações, conferências e, por fim, limpeza e relatório.
        new("overview", "Visão geral", SymbolRegular.Home24),
        new("drivers", "Drivers", SymbolRegular.Wrench24),
        new("updates", "Windows Update", SymbolRegular.ArrowSyncCircle24),
        new("apps", "Aplicativos", SymbolRegular.Apps24),
        new("data", "Dados do usuário", SymbolRegular.Folder24),
        new("network", "Rede", SymbolRegular.Globe24),
        new("domain", "Domínio", SymbolRegular.Building24),
        new("users", "Usuários", SymbolRegular.People24),
        new("sharing", "Impressoras e rede", SymbolRegular.Print24),
        new("system", "Sistema", SymbolRegular.Settings24),
        new("shell", "Atalhos e padrões", SymbolRegular.Pin24),
        new("health", "Saúde do hardware", SymbolRegular.HeartPulse24),
        new("diagnostics", "Diagnóstico", SymbolRegular.Pulse24),
        new("bitlocker", "BitLocker", SymbolRegular.LockClosed24),
        new("cleanup", "Limpeza final", SymbolRegular.Broom24),
        new("report", "Relatório", SymbolRegular.DocumentText24),
    ];

    public bool IsOverview => SelectedSection.Key == "overview";

    public bool IsApps => SelectedSection.Key == "apps";

    public bool IsDiagnostics => SelectedSection.Key == "diagnostics";

    public bool IsBitLocker => SelectedSection.Key == "bitlocker";

    public bool IsReport => SelectedSection.Key == "report";

    public bool IsDrivers => SelectedSection.Key == "drivers";

    public bool IsNetwork => SelectedSection.Key == "network";

    public bool IsDomain => SelectedSection.Key == "domain";

    public bool IsSystem => SelectedSection.Key == "system";

    public bool IsUsers => SelectedSection.Key == "users";

    public bool IsSharing => SelectedSection.Key == "sharing";

    public bool HasReport => LastReportPath is not null;

    public ObservableCollection<DiagnosticGroupView> Groups { get; } = [];

    public ObservableCollection<string> Warnings { get; } = [];

    public ObservableCollection<BitLockerRow> BitLockerVolumes { get; } = [];

    public string AppsSummary { get; private set; } = string.Empty;

    public bool AppsNeedAttention { get; private set; }

    public string RebootText => Queue.State?.RebootPending == true
        ? "Alguns aplicativos pedem reinício"
        : "Não é necessário pela fila";

    public string ComputerName => Text("system.name");

    public string Membership => Text("system.membership");

    public string NetworkText => Text("network.connectivity");

    public string Ipv4Text => Text("network.ipv4");

    public string WindowsText => Text("system.os");

    public string CpuText => Text("hardware.cpu");

    public string MemoryOverviewText => "Memória: " + Text("hardware.memory");

    public string DevicesOverviewText => "Dispositivos com problema: " + Text("devices.problems");

    public string SecurityText => $"TPM: {Text("security.tpm")}{Environment.NewLine}Inicialização segura: {Text("security.secureboot")}";

    public string BitLockerStatusText => Diagnostics?.BitLocker is not { } bl
        ? "Coletando…"
        : bl.Status == ProbeStatus.Available
            ? bl.Volumes.Count == 0 ? "Nenhum volume informado." : string.Empty
            : DiagnosticCatalog.StatusLabel(bl.Status) + (bl.Message is { Length: > 0 } m ? $": {m}" : ".");

    public bool HasBitLockerStatus => BitLockerStatusText.Length > 0;

    public string BitLockerPreferenceText => _preventEncryptionOverride is { } prevent
        ? (prevent ? "impedida neste computador" : "padrão do Windows (pode criptografar sozinho)")
        : Diagnostics?.BitLocker is { } bl ? BitLockerText.Preference(bl) : "Coletando…";

    public bool HasWarnings => Warnings.Count > 0;

    public async Task StartAsync()
    {
        await LoadDriverBackupAsync().ConfigureAwait(true);
        await LoadChecksAsync().ConfigureAwait(true);
        LoadTweaks();
        ResumeUpdatesIfAsked();
        // A consulta ao Windows Update só lê: as pendências já aparecem na visão geral.
        var scan = IsInstallingUpdates ? Task.CompletedTask : ScanUpdatesAsync();
        await Task.WhenAll(RefreshAsync(), LoadNetworkAsync(), LoadSystemAsync(), LoadSharingAsync(), ScanDevicesAsync(), LoadShellAsync(),
            ReadHealthAsync(), MeasureCleanupAsync(), scan).ConfigureAwait(true);
    }

    [RelayCommand(CanExecute = nameof(CanRefresh))]
    private async Task RefreshAsync()
    {
        IsCollecting = true;
        CollectedText = "Coletando informações do computador…";
        try
        {
            Diagnostics = await DiagnosticsCollector.CollectAsync(CancellationToken.None).ConfigureAwait(true);
            CollectedText = $"Coletado às {Diagnostics.CollectedUtc.ToLocalTime():HH:mm:ss}";
            await LoadInstallLogsAsync().ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            CollectedText = "Coleta cancelada.";
        }
        finally
        {
            IsCollecting = false;
        }
    }

    private bool CanRefresh() => !IsCollecting;

    [RelayCommand]
    private void ShowSection(string key)
    {
        if (Sections.FirstOrDefault(s => s.Key == key) is { } section)
        {
            SelectedSection = section;
        }
    }

    [RelayCommand(CanExecute = nameof(CanRefresh))]
    private async Task ExportReportAsync()
    {
        var root = Queue.DeploymentRoot ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "WinForge");
        var version = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "dev";
        var plus = version.IndexOf('+', StringComparison.Ordinal);
        if (plus > 0)
        {
            version = version[..plus];
        }

        try
        {
            var report = SetupReportBuilder.Build(Queue.Manifest, Queue.State, Diagnostics, HideIdentifiers, DateTime.UtcNow, version,
                DriverResults.Count > 0 ? [.. DriverResults.Select(static r => r.Result)] : Queue.DriverResults);
            await SetupReportBuilder.WriteAsync(report, Path.Combine(root, "Reports"), CancellationToken.None).ConfigureAwait(true);
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Salvar o relatório de entrega em PDF",
                Filter = "PDF (*.pdf)|*.pdf",
                FileName = $"Relatorio-{Environment.MachineName}-{DateTime.Now:yyyy-MM-dd}.pdf",
                InitialDirectory = LastReportPath is { } last ? Path.GetDirectoryName(last) : Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            };
            if (dialog.ShowDialog() != true)
            {
                return;
            }

            var pdf = SimplePdf.FromMarkdown(SetupReportBuilder.ToMarkdown(report) + DeliveryExtras(), $"WinForge {version} · {Environment.MachineName}");
            await File.WriteAllBytesAsync(dialog.FileName, pdf).ConfigureAwait(true);
            LastReportPath = dialog.FileName;
            _snackbar.Show("Relatório salvo", dialog.FileName, ControlAppearance.Secondary,
                new SymbolIcon(SymbolRegular.CheckmarkCircle24) { Filled = true }, TimeSpan.FromSeconds(4));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _snackbar.Show("Não foi possível exportar", ex.Message, ControlAppearance.Danger,
                new SymbolIcon(SymbolRegular.ErrorCircle24), TimeSpan.FromSeconds(8));
        }
    }

    [RelayCommand]
    private void OpenReportFolder()
    {
        if (LastReportPath is not null && Path.GetDirectoryName(LastReportPath) is { } folder)
        {
            Process.Start(new ProcessStartInfo { FileName = folder, UseShellExecute = true });
        }
    }

    /// <summary>Partes do relatório de entrega que só o painel conhece: alterações, Windows Update e saúde do hardware.</summary>
    private string DeliveryExtras()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine().AppendLine("## Alterações feitas no Setup Center").AppendLine();
        sb.AppendLine(RestorePoint.NoticeText);
        foreach (var change in RestorePoint.Changes)
        {
            sb.AppendLine("- " + change);
        }

        if (UpdateLog.Count > 0)
        {
            sb.AppendLine().AppendLine("## Windows Update").AppendLine().AppendLine(UpdateRunText);
            foreach (var line in UpdateLog)
            {
                sb.AppendLine("- " + line);
            }
        }

        if (Health is not null)
        {
            sb.AppendLine().AppendLine("## Saúde do hardware").AppendLine();
            foreach (var row in HealthRows)
            {
                sb.AppendLine($"- **{row.Title}:** {row.Summary}" + (row.HasDetails ? $" ({row.Details})" : string.Empty));
            }

            sb.AppendLine("- **Memória:** " + MemoryText);
        }

        return sb.ToString();
    }

    /// <summary>Mudanças de volume são feitas pelo usuário na interface nativa do Windows.</summary>
    [RelayCommand]
    private static void OpenBitLockerSettings()
    {
        var control = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "control.exe")) { UseShellExecute = false };
        control.ArgumentList.Add("/name");
        control.ArgumentList.Add("Microsoft.BitLockerDriveEncryption");
        Process.Start(control);
    }

    [RelayCommand]
    private static void OpenDeviceEncryptionSettings() =>
        Process.Start(new ProcessStartInfo { FileName = "ms-settings:deviceencryption", UseShellExecute = true });

    [RelayCommand]
    private void BackToQueue() => BackToQueueRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>Atualiza resumo e avisos depois de voltar da fila.</summary>
    public void RefreshApps()
    {
        UpdateApps();
        RefreshCleanup();
        OnPropertyChanged(nameof(AppsSummary));
        OnPropertyChanged(nameof(AppsNeedAttention));
        OnPropertyChanged(nameof(RebootText));
        OnPropertyChanged(nameof(HasWarnings));
    }

    [RelayCommand]
    private static void Finish()
    {
        System.Windows.Application.Current.Shutdown();
    }

    partial void OnDiagnosticsChanged(DiagnosticsSnapshot? value)
    {
        Groups.Clear();
        BitLockerVolumes.Clear();
        if (value is not null)
        {
            foreach (var group in value.Items.GroupBy(static i => i.Group))
            {
                Groups.Add(new DiagnosticGroupView(DiagnosticCatalog.GroupTitle(group.Key), Symbol(group.Key), [.. group.Select(Row)]));
            }

            foreach (var v in value.BitLocker.Volumes)
            {
                BitLockerVolumes.Add(new BitLockerRow(v.MountPoint, BitLockerText.VolumeType(v.VolumeType),
                    BitLockerText.VolumeStatus(v.VolumeStatus, v.EncryptionPercentage), BitLockerText.Protection(v.ProtectionStatus),
                    string.IsNullOrEmpty(v.EncryptionMethod) || v.EncryptionMethod == "None" ? "—" : v.EncryptionMethod));
            }
        }

        UpdateApps();
        LoadEncryptionPreference();
        OnPropertyChanged(string.Empty);
    }

    private void UpdateApps()
    {
        var items = Queue.Items;
        var ok = items.Count(static i => i.Status is PackageStatus.Succeeded or PackageStatus.RebootPending);
        var failed = items.Count(static i => i.Status is PackageStatus.Failed or PackageStatus.Unknown);
        var skipped = items.Count(static i => i.Status is PackageStatus.Skipped);
        var pending = items.Count(static i => i.Status is PackageStatus.Pending);
        AppsNeedAttention = failed + pending > 0;
        AppsSummary = items.Count == 0
            ? "Nenhum aplicativo na fila"
            : string.Join(" · ", new[]
            {
                $"{ok} instalado{(ok == 1 ? string.Empty : "s")}",
                failed > 0 ? $"{failed} com falha" : null,
                skipped > 0 ? $"{skipped} ignorado{(skipped == 1 ? string.Empty : "s")}" : null,
                pending > 0 ? $"{pending} não executado{(pending == 1 ? string.Empty : "s")}" : null,
            }.Where(static s => s is not null));

        Warnings.Clear();
        foreach (var warning in PanelWarnings.Build(Queue.State, Diagnostics))
        {
            Warnings.Add(warning);
        }
    }

    private string Text(string id) => Diagnostics?.Find(id) switch
    {
        null => "…",
        { Status: ProbeStatus.Available, Value: { } v } => v,
        { Status: var s } => DiagnosticCatalog.StatusLabel(s),
    };

    private static DiagnosticRow Row(DiagnosticItem item) => item.Status switch
    {
        ProbeStatus.Available => new DiagnosticRow(item.Label, item.Value ?? string.Empty, "ok"),
        ProbeStatus.Unavailable => new DiagnosticRow(item.Label, DiagnosticCatalog.StatusLabel(item.Status), "muted"),
        ProbeStatus.Error => new DiagnosticRow(item.Label, DiagnosticCatalog.StatusLabel(item.Status) + (item.Value is { Length: > 0 } m ? $": {m}" : string.Empty), "error"),
        _ => new DiagnosticRow(item.Label, DiagnosticCatalog.StatusLabel(item.Status), "warn"),
    };

    private static SymbolRegular Symbol(DiagnosticGroup group) => group switch
    {
        DiagnosticGroup.System => SymbolRegular.Desktop24,
        DiagnosticGroup.Hardware => SymbolRegular.DeveloperBoard24,
        DiagnosticGroup.Storage => SymbolRegular.Storage24,
        DiagnosticGroup.Network => SymbolRegular.Globe24,
        DiagnosticGroup.Security => SymbolRegular.Shield24,
        DiagnosticGroup.Licensing => SymbolRegular.Certificate24,
        DiagnosticGroup.Devices => SymbolRegular.PlugDisconnected24,
        DiagnosticGroup.Reboot => SymbolRegular.ArrowClockwise24,
        _ => SymbolRegular.Info24,
    };
}
