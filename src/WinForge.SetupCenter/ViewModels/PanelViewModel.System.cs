using System.Diagnostics;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinForge.Application.Network;
using WinForge.Core.Diagnostics;
using WinForge.Core.Licensing;
using WinForge.Core.Network;
using WinForge.Core.Security;
using WinForge.Windows.Security;
using Wpf.Ui.Controls;

namespace WinForge.SetupCenter.ViewModels;

public sealed record PlanOption(PowerPlan Plan, string Label);

/// <summary>Seção "Sistema" do painel: energia, Área de Trabalho Remota, proxy e ativação.</summary>
public sealed partial class PanelViewModel
{
    [ObservableProperty] private PlanOption? _selectedPlan;
    [ObservableProperty] private string _monitorAc = string.Empty;
    [ObservableProperty] private string _monitorDc = string.Empty;
    [ObservableProperty] private string _sleepAc = string.Empty;
    [ObservableProperty] private string _sleepDc = string.Empty;
    [ObservableProperty] private bool _hasBattery;
    [ObservableProperty] private string _currentPlanText = "…";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPowerMessage))]
    private string? _powerMessage;

    [ObservableProperty] private string _powerMessageKind = "ok";

    [ObservableProperty] private bool _rdpAvailable = true;
    [ObservableProperty] private bool _rdpEnabled;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RdpOff))]
    private bool _rdpWanted;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRdpMessage))]
    private string? _rdpMessage;

    [ObservableProperty] private string _rdpMessageKind = "ok";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProxyOn))]
    private bool _proxyOff = true;

    [ObservableProperty] private string _proxyHost = string.Empty;
    [ObservableProperty] private string _proxyPort = string.Empty;
    [ObservableProperty] private string _proxyExceptions = string.Empty;
    [ObservableProperty] private bool _proxyBypassLocal = true;
    [ObservableProperty] private bool _proxySystem;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProxyMessage))]
    private string? _proxyMessage;

    [ObservableProperty] private string _proxyMessageKind = "ok";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyPowerCommand), nameof(ApplyRdpCommand), nameof(ApplyProxyCommand), nameof(ApplySysMainCommand))]
    private bool _isSystemBusy;

    public IReadOnlyList<PlanOption> PlanOptions { get; } =
    [
        new(PowerPlan.PowerSaver, PowerPlans.Label(PowerPlan.PowerSaver)),
        new(PowerPlan.Balanced, PowerPlans.Label(PowerPlan.Balanced)),
        new(PowerPlan.HighPerformance, PowerPlans.Label(PowerPlan.HighPerformance)),
    ];

    public bool HasPowerMessage => PowerMessage is not null;

    public bool HasRdpMessage => RdpMessage is not null;

    public bool HasProxyMessage => ProxyMessage is not null;

    public bool RdpOff
    {
        get => !RdpWanted;
        set => RdpWanted = !value;
    }

    public bool ProxyOn
    {
        get => !ProxyOff;
        set => ProxyOff = !value;
    }

    public string RdpStatusText => !RdpAvailable ? "Não disponível no Windows Home" : RdpEnabled ? "Ativada" : "Desativada";

    public string ActivationText => Text("licensing.activation");

    private async Task LoadSystemAsync()
    {
        EnsureServices();
        try
        {
            var power = await _system!.ReadPowerAsync(CancellationToken.None).ConfigureAwait(true);
            SelectedPlan = PlanOptions.FirstOrDefault(o => o.Plan == power.Plan) ?? PlanOptions[0];
            CurrentPlanText = power.PlanName ?? PowerPlans.Label(power.Plan);
            MonitorAc = Minutes(power.MonitorAc);
            MonitorDc = Minutes(power.MonitorDc);
            SleepAc = Minutes(power.SleepAc);
            SleepDc = Minutes(power.SleepDc);
            HasBattery = power.HasBattery;
        }
        catch (Exception ex) when (ex is InvalidOperationException or TimeoutException or System.ComponentModel.Win32Exception)
        {
            ShowPower("Não foi possível ler a energia: " + ex.Message, "error");
        }

        var rdp = _system!.ReadRdp();
        RdpAvailable = rdp.Available;
        RdpEnabled = rdp.Enabled;
        RdpWanted = rdp.Enabled;
        OnPropertyChanged(nameof(RdpStatusText));
        await LoadSysMainAsync().ConfigureAwait(true);

        var proxy = _system.ReadProxy();
        ProxyOff = !proxy.Enabled;
        if (proxy.Server is { } server && server.LastIndexOf(':') is var colon and > 0)
        {
            ProxyHost = server[..colon];
            ProxyPort = server[(colon + 1)..];
        }

        var bypass = proxy.Bypass ?? string.Empty;
        ProxyBypassLocal = proxy.Bypass is null || bypass.Contains("<local>", StringComparison.OrdinalIgnoreCase);
        ProxyExceptions = ProxyInput.BuildBypass(bypass, bypassLocal: false).Replace(";", "; ", StringComparison.Ordinal);
        await LoadOemKeyAsync().ConfigureAwait(true);
    }

    [ObservableProperty] private string _oemKeyText = "Chave na placa-mãe: verificando…";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasOemKeyWarning))]
    private string? _oemKeyWarning;

    public bool HasOemKeyWarning => OemKeyWarning is not null;

    /// <summary>Chave de fábrica: só edição e final; avisa quando a edição instalada é outra (não ativa sozinho).</summary>
    private async Task LoadOemKeyAsync()
    {
        OemKeyInfo key;
        string? installed;
        if (Queue.IsDemo)
        {
            (key, installed) = (new OemKeyInfo("3V66T", "Professional"), "Core");
        }
        else
        {
            installed = OemKeyReader.InstalledEditionId();
            try
            {
                key = await OemKeyReader.ReadAsync(CancellationToken.None).ConfigureAwait(true);
            }
            catch (Exception ex) when (ex is InvalidOperationException or TimeoutException or System.ComponentModel.Win32Exception)
            {
                OemKeyText = "Chave na placa-mãe: não foi possível verificar";
                return;
            }
        }

        OemKeyText = "Chave na placa-mãe: " + OemKeyRules.Describe(key);
        OemKeyWarning = OemKeyRules.Mismatch(key, installed);
    }

    private bool SystemIdle() => !IsSystemBusy;

    [RelayCommand(CanExecute = nameof(SystemIdle))]
    private async Task ApplyPowerAsync()
    {
        if (SelectedPlan is null)
        {
            return;
        }

        var values = new[] { MonitorAc, MonitorDc, SleepAc, SleepDc }.Select(ParseMinutes).ToArray();
        if (values.Any(static v => v is null))
        {
            ShowPower("Use minutos de 0 a 999 (0 = nunca).", "error");
            return;
        }

        IsSystemBusy = true;
        await Queue.EnsureRestorePointAsync("alterar a energia").ConfigureAwait(true);
        try
        {
            var r = await _system!.SetPowerAsync(SelectedPlan.Plan, values[0]!.Value, HasBattery ? values[1]!.Value : values[0]!.Value,
                values[2]!.Value, HasBattery ? values[3]!.Value : values[2]!.Value, CancellationToken.None).ConfigureAwait(true);
            ShowPower(r.Message, r.Succeeded ? "ok" : "error");
            if (r.Succeeded)
            {
                CurrentPlanText = SelectedPlan.Label;
            }
        }
        finally
        {
            IsSystemBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(SystemIdle))]
    private async Task ApplyRdpAsync()
    {
        if (RdpWanted == RdpEnabled)
        {
            ShowRdp(RdpEnabled ? "A Área de Trabalho Remota já está ativada." : "A Área de Trabalho Remota já está desativada.", "muted");
            return;
        }

        if (RdpWanted)
        {
            var confirm = System.Windows.MessageBox.Show(
                "Ativar a Área de Trabalho Remota?\n\nO computador passa a aceitar conexões remotas na rede local, com autenticação em nível de rede. Nunca exponha à internet.",
                "WinForge Setup Center", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Warning);
            if (confirm != System.Windows.MessageBoxResult.Yes)
            {
                return;
            }
        }

        IsSystemBusy = true;
        await Queue.EnsureRestorePointAsync("alterar a Área de Trabalho Remota").ConfigureAwait(true);
        try
        {
            var r = await _system!.SetRdpAsync(RdpWanted, CancellationToken.None).ConfigureAwait(true);
            ShowRdp(r.Message, r.Succeeded ? "ok" : "error");
            if (r.Succeeded)
            {
                RdpEnabled = RdpWanted;
                OnPropertyChanged(nameof(RdpStatusText));
            }
        }
        finally
        {
            IsSystemBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(SystemIdle))]
    private async Task ApplyProxyAsync()
    {
        string? server = null;
        string? bypass = null;
        if (ProxyOn)
        {
            var errors = ProxyInput.Validate(ProxyHost, ProxyPort, out server);
            if (errors.Count > 0)
            {
                ShowProxy(string.Join(" ", errors), "error");
                return;
            }

            bypass = ProxyInput.BuildBypass(ProxyExceptions, ProxyBypassLocal);
        }

        IsSystemBusy = true;
        await Queue.EnsureRestorePointAsync("alterar o proxy").ConfigureAwait(true);
        try
        {
            var r = await _system!.SetProxyAsync(server, bypass, ProxySystem, CancellationToken.None).ConfigureAwait(true);
            ShowProxy(r.Message, r.Succeeded ? "ok" : "error");
        }
        finally
        {
            IsSystemBusy = false;
        }
    }

    /// <summary>Ativação só pela tela oficial do Windows (sem chaves pelo WinForge).</summary>
    [RelayCommand]
    private static void OpenActivation() =>
        Process.Start(new ProcessStartInfo { FileName = "ms-settings:activation", UseShellExecute = true })?.Dispose();

    private void Toast(string title, string message) =>
        _snackbar.Show(title, message, ControlAppearance.Secondary, new SymbolIcon(SymbolRegular.CheckmarkCircle24) { Filled = true }, TimeSpan.FromSeconds(4));

    /// <summary>Sucesso vira toast (some sozinho); erro e aviso ficam no card até a próxima ação.</summary>
    private void Report(string title, string message, string kind, Action<string?> setMessage, Action<string> setKind)
    {
        if (kind == "ok")
        {
            setMessage(null);
            Toast(title, message);
        }
        else
        {
            setKind(kind);
            setMessage(message);
        }
    }

    private static string Minutes(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;

    private static int? ParseMinutes(string text) =>
        int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var v) && v <= 999 ? v : null;

    private void ShowPower(string message, string kind) =>
        Report("Energia", message, kind, m => PowerMessage = m, k => PowerMessageKind = k);

    private void ShowRdp(string message, string kind) =>
        Report("Área de Trabalho Remota", message, kind, m => RdpMessage = m, k => RdpMessageKind = k);

    private void ShowProxy(string message, string kind) =>
        Report("Proxy", message, kind, m => ProxyMessage = m, k => ProxyMessageKind = k);
}
