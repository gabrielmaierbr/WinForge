using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinForge.Application.Network;
using WinForge.Core.Diagnostics;
using WinForge.Core.Network;
using WinForge.SetupCenter.Services;
using WinForge.Windows.Network;
using Wpf.Ui.Controls;

namespace WinForge.SetupCenter.ViewModels;

/// <summary>
/// Rede (DNS) e Domínio no painel (docs/05, Etapas 4 e 5). Nada é alterado ao abrir: só ao clicar e confirmar.
/// DNS anterior fica salvo para desfazer; a senha do domínio nunca é gravada.
/// </summary>
public sealed partial class PanelViewModel
{
    private INetworkConfigurator? _network;
    private IDomainJoiner? _joiner;
    private ISystemSettings? _system;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAdapter))]
    private NetworkAdapterInfo? _selectedAdapter;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyDnsCommand), nameof(UndoDnsCommand), nameof(ReloadNetworkCommand))]
    private bool _isNetworkBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DnsManual))]
    private bool _dnsAutomatic = true;

    [ObservableProperty]
    private string _dnsPrimary = string.Empty;

    [ObservableProperty]
    private string _dnsSecondary = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNetworkMessage))]
    private string? _networkMessage;

    [ObservableProperty]
    private string _networkMessageKind = "ok";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UndoDnsCommand))]
    private DnsSnapshot? _dnsSnapshot;

    [ObservableProperty]
    private string _domainName = string.Empty;

    [ObservableProperty]
    private string _domainAccount = string.Empty;

    [ObservableProperty]
    private string _domainPassword = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(JoinDomainCommand))]
    private bool _isJoining;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDomainMessage))]
    private string? _domainMessage;

    [ObservableProperty]
    private string _domainMessageKind = "ok";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(JoinDomainCommand))]
    private bool _joinSucceeded;

    public ObservableCollection<NetworkAdapterInfo> Adapters { get; } = [];

    public bool HasAdapter => SelectedAdapter is not null;

    public bool DnsManual
    {
        get => !DnsAutomatic;
        set => DnsAutomatic = !value;
    }

    public bool HasNetworkMessage => NetworkMessage is not null;

    public bool HasDomainMessage => DomainMessage is not null;

    public string AdapterIpv4 => SelectedAdapter?.Ipv4 ?? "—";

    public string AdapterMask => SelectedAdapter?.Mask ?? "—";

    public string AdapterGateway => SelectedAdapter?.Gateway ?? "—";

    public string AdapterDns => SelectedAdapter is { DnsServers.Count: > 0 } a
        ? string.Join(", ", a.DnsServers) + (a.DnsIsStatic ? " (manual)" : " (automático)")
        : "—";

    public string AdapterMode => SelectedAdapter is null ? "—" : SelectedAdapter.Dhcp ? "Automático (DHCP)" : "Manual (IP fixo)";

    /// <summary>Home não ingressa em domínio.</summary>
    public bool IsHomeEdition => Diagnostics?.Find("system.os") is { Status: ProbeStatus.Available, Value: { } os }
        && os.Contains("Home", StringComparison.OrdinalIgnoreCase);

    public string MembershipText => Text("system.membership");

    private string SnapshotPath => Path.Combine(Queue.DeploymentRoot ?? Path.GetTempPath(), "State", "dns-snapshot.json");

    private void EnsureServices()
    {
        _network ??= Queue.IsDemo ? new DemoData.SimulatedNetwork(new PowerShellNetworkConfigurator()) : new PowerShellNetworkConfigurator();
        _joiner ??= Queue.IsDemo ? new DemoData.SimulatedDomainJoiner() : new NetJoinDomainJoiner();
        _system ??= Queue.IsDemo ? new DemoData.SimulatedSystem(new WindowsSystemSettings()) : new WindowsSystemSettings();
    }

    private async Task LoadNetworkAsync()
    {
        EnsureServices();
        DnsSnapshot = await NetworkJson.LoadSnapshotAsync(SnapshotPath, CancellationToken.None).ConfigureAwait(true);
        await LoadIpSnapshotAsync().ConfigureAwait(true);
        await ReloadNetworkAsync().ConfigureAwait(true);
    }

    [RelayCommand(CanExecute = nameof(NetworkIdle))]
    private async Task ReloadNetworkAsync()
    {
        EnsureServices();
        IsNetworkBusy = true;
        try
        {
            var keep = SelectedAdapter?.InterfaceIndex;
            var adapters = await _network!.ReadAsync(CancellationToken.None).ConfigureAwait(true);
            Adapters.Clear();
            foreach (var a in adapters)
            {
                Adapters.Add(a);
            }

            SelectedAdapter = Adapters.FirstOrDefault(a => a.InterfaceIndex == keep) ?? Adapters.FirstOrDefault();
            if (Adapters.Count == 0)
            {
                ShowNetwork("Nenhum adaptador de rede conectado.", "warn");
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or TimeoutException or System.Text.Json.JsonException)
        {
            ShowNetwork(ex.Message, "error");
        }
        finally
        {
            IsNetworkBusy = false;
        }
    }

    partial void OnSelectedAdapterChanged(NetworkAdapterInfo? value)
    {
        DnsAutomatic = value is null || !value.DnsIsStatic;
        DnsPrimary = value is { DnsIsStatic: true, DnsServers.Count: > 0 } ? value.DnsServers[0] : string.Empty;
        DnsSecondary = value is { DnsIsStatic: true, DnsServers.Count: > 1 } ? value.DnsServers[1] : string.Empty;
        OnPropertyChanged(nameof(AdapterIpv4));
        OnPropertyChanged(nameof(AdapterMask));
        OnPropertyChanged(nameof(AdapterGateway));
        OnPropertyChanged(nameof(AdapterDns));
        OnPropertyChanged(nameof(AdapterMode));
        LoadIpFields(value);
    }

    private bool NetworkIdle() => !IsNetworkBusy;

    [RelayCommand(CanExecute = nameof(NetworkIdle))]
    private async Task ApplyDnsAsync()
    {
        if (SelectedAdapter is not { } adapter)
        {
            return;
        }

        IReadOnlyList<string>? servers = null;
        if (DnsManual)
        {
            var errors = DnsInput.Validate(DnsPrimary, DnsSecondary, out var list);
            if (errors.Count > 0)
            {
                ShowNetwork(string.Join(" ", errors), "error");
                return;
            }

            servers = list;
        }

        var before = adapter.DnsServers.Count > 0 ? string.Join(", ", adapter.DnsServers) : "nenhum";
        var after = servers is null ? "automático (DHCP)" : string.Join(", ", servers);
        var confirm = System.Windows.MessageBox.Show(
            $"Alterar o DNS de \"{adapter.Alias}\"?\n\nAntes: {before}\nDepois: {after}\n\nO DNS anterior fica salvo e pode ser desfeito.",
            "WinForge Setup Center", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Question);
        if (confirm != System.Windows.MessageBoxResult.Yes)
        {
            return;
        }

        IsNetworkBusy = true;
        await Queue.EnsureRestorePointAsync("alterar o DNS").ConfigureAwait(true);
        try
        {
            var snapshot = new DnsSnapshot(adapter.InterfaceIndex, adapter.Alias, adapter.DnsServers, adapter.DnsIsStatic, DateTime.UtcNow);
            await NetworkJson.SaveSnapshotAsync(SnapshotPath, snapshot, CancellationToken.None).ConfigureAwait(true);
            DnsSnapshot = snapshot;
            await _network!.SetDnsAsync(adapter.InterfaceIndex, servers, CancellationToken.None).ConfigureAwait(true);
            var test = await ResolveAsync(DomainName.Length > 0 && DomainInput.ValidateDomain(DomainName) is null ? DomainName : "www.microsoft.com").ConfigureAwait(true);
            ShowNetwork($"DNS alterado para {after}. {test}", test.StartsWith("Atenção", StringComparison.Ordinal) ? "warn" : "ok");
        }
        catch (Exception ex) when (ex is InvalidOperationException or TimeoutException or IOException or ArgumentException)
        {
            ShowNetwork(ex.Message, "error");
        }
        finally
        {
            IsNetworkBusy = false;
        }

        await ReloadNetworkAsync().ConfigureAwait(true);
    }

    private bool CanUndoDns() => !IsNetworkBusy && DnsSnapshot is not null;

    [RelayCommand(CanExecute = nameof(CanUndoDns))]
    private async Task UndoDnsAsync()
    {
        if (DnsSnapshot is not { } s)
        {
            return;
        }

        IsNetworkBusy = true;
        try
        {
            await _network!.SetDnsAsync(s.InterfaceIndex, s.WasStatic && s.Servers.Count > 0 ? s.Servers : null, CancellationToken.None).ConfigureAwait(true);
            File.Delete(SnapshotPath);
            DnsSnapshot = null;
            ShowNetwork($"DNS de \"{s.Alias}\" voltou ao que era antes.", "ok");
        }
        catch (Exception ex) when (ex is InvalidOperationException or TimeoutException or IOException or ArgumentException)
        {
            ShowNetwork("Não foi possível desfazer: " + ex.Message, "error");
        }
        finally
        {
            IsNetworkBusy = false;
        }

        await ReloadNetworkAsync().ConfigureAwait(true);
    }

    private bool CanJoin() => !IsJoining && !JoinSucceeded;

    partial void OnIsNetworkBusyChanged(bool value)
    {
        ApplyIpCommand.NotifyCanExecuteChanged();
        UndoIpCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanJoin))]
    private async Task JoinDomainAsync()
    {
        EnsureServices();
        var error = DomainInput.ValidateDomain(DomainName) ?? DomainInput.ValidateAccount(DomainAccount)
            ?? (string.IsNullOrEmpty(DomainPassword) ? "Informe a senha da conta." : null)
            ?? (IsHomeEdition ? "O Windows Home não pode ingressar em domínio." : null);
        if (error is not null)
        {
            ShowDomain(error, "error");
            return;
        }

        var domain = DomainName.Trim();
        IsJoining = true;
        await Queue.EnsureRestorePointAsync("ingressar no domínio").ConfigureAwait(true);
        ShowDomain("Procurando o domínio…", "muted");
        try
        {
            // O domínio precisa ser encontrado pelo DNS (normalmente o DNS do servidor do domínio, em Rede).
            if (!Queue.IsDemo && !await CanResolveAsync(domain).ConfigureAwait(true))
            {
                ShowDomain($"O DNS não encontrou \"{domain}\". Em Rede, use como DNS o servidor do domínio e tente de novo.", "error");
                return;
            }

            ShowDomain("Ingressando no domínio…", "muted");
            var account = DomainInput.NormalizeAccount(DomainAccount, domain);
            var result = await _joiner!.JoinAsync(domain, account, DomainPassword, Renamed, CancellationToken.None).ConfigureAwait(true);
            JoinSucceeded = result.Succeeded;
            ShowDomain(result.Message, result.Succeeded ? "ok" : "error");
        }
        finally
        {
            DomainPassword = string.Empty;
            IsJoining = false;
        }
    }

    [RelayCommand]
    private void RestartNow()
    {
        if (Queue.IsDemo)
        {
            ShowDomain("Modo demonstração: o computador não é reiniciado.", "muted");
            return;
        }

        var confirm = System.Windows.MessageBox.Show("Reiniciar o computador agora para concluir o ingresso no domínio?",
            "WinForge Setup Center", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Question);
        if (confirm == System.Windows.MessageBoxResult.Yes)
        {
            var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "shutdown.exe")) { UseShellExecute = false, CreateNoWindow = true };
            foreach (var arg in new[] { "/r", "/t", "5" })
            {
                info.ArgumentList.Add(arg);
            }

            Process.Start(info)?.Dispose();
        }
    }

    private static async Task<bool> CanResolveAsync(string host)
    {
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
            var addresses = await System.Net.Dns.GetHostAddressesAsync(host, timeout.Token).ConfigureAwait(true);
            return addresses.Length > 0;
        }
        catch (Exception ex) when (ex is System.Net.Sockets.SocketException or OperationCanceledException or ArgumentException)
        {
            return false;
        }
    }

    private static async Task<string> ResolveAsync(string host) =>
        await CanResolveAsync(host).ConfigureAwait(true)
            ? $"Teste: \"{host}\" foi encontrado."
            : $"Atenção: \"{host}\" não foi encontrado com o novo DNS.";

    private void ShowNetwork(string message, string kind) =>
        Report("DNS", message, kind, m => NetworkMessage = m, k => NetworkMessageKind = k);

    private void ShowDomain(string message, string kind) =>
        Report("Domínio", message, kind, m => DomainMessage = m, k => DomainMessageKind = k);
}
