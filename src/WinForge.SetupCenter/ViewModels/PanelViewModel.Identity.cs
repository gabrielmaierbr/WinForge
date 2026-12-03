using System.IO;
using System.Net.NetworkInformation;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinForge.Application.Network;
using WinForge.Core.Network;
using WinForge.Core.Project;
using Wpf.Ui.Controls;

namespace WinForge.SetupCenter.ViewModels;

/// <summary>IP fixo (Rede) e troca do nome do computador (Domínio). Só alteram com clique e confirmação.</summary>
public sealed partial class PanelViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IpManual))]
    private bool _ipAutomatic = true;

    [ObservableProperty]
    private string _ipAddress = string.Empty;

    [ObservableProperty]
    private string _ipMask = string.Empty;

    [ObservableProperty]
    private string _ipGateway = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasIpMessage))]
    private string? _ipMessage;

    [ObservableProperty]
    private string _ipMessageKind = "ok";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UndoIpCommand))]
    private IpSnapshot? _ipSnapshot;

    [ObservableProperty]
    private string _newComputerName = string.Empty;

    [ObservableProperty]
    private string _renameAccount = string.Empty;

    [ObservableProperty]
    private string _renamePassword = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RenameComputerCommand))]
    private bool _isRenaming;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRenameMessage))]
    private string? _renameMessage;

    [ObservableProperty]
    private string _renameMessageKind = "ok";

    /// <summary>Nome trocado nesta sessão (o ingresso usa o novo nome antes de reiniciar).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NeedsRestart))]
    private bool _renamed;

    public bool IpManual
    {
        get => !IpAutomatic;
        set => IpAutomatic = !value;
    }

    public bool HasIpMessage => IpMessage is not null;

    public bool HasRenameMessage => RenameMessage is not null;

    public bool IsDomainJoined => MembershipText.StartsWith("Domínio", StringComparison.Ordinal);

    public bool NeedsRestart => Renamed || JoinSucceeded;

    private string IpSnapshotPath => Path.Combine(Queue.DeploymentRoot ?? Path.GetTempPath(), "State", "ip-snapshot.json");

    partial void OnJoinSucceededChanged(bool value) => OnPropertyChanged(nameof(NeedsRestart));

    private void LoadIpFields(NetworkAdapterInfo? adapter)
    {
        IpAutomatic = adapter is null || adapter.Dhcp;
        IpAddress = adapter?.Ipv4 ?? string.Empty;
        IpMask = adapter?.Mask ?? string.Empty;
        IpGateway = adapter?.Gateway ?? string.Empty;
    }

    private async Task LoadIpSnapshotAsync() =>
        IpSnapshot = await NetworkJson.LoadIpSnapshotAsync(IpSnapshotPath, CancellationToken.None).ConfigureAwait(true);

    [RelayCommand(CanExecute = nameof(NetworkIdle))]
    private async Task ApplyIpAsync()
    {
        if (SelectedAdapter is not { } adapter)
        {
            return;
        }

        Ipv4Static? config = null;
        if (IpManual)
        {
            var errors = Ipv4Input.Validate(IpAddress, IpMask, IpGateway, out config);
            if (errors.Count > 0)
            {
                ShowIp(string.Join(" ", errors), "error");
                return;
            }

            // Sem DHCP o DNS automático deixa de existir: exige DNS manual antes.
            if (!adapter.DnsIsStatic)
            {
                ShowIp("Com IP fixo o DNS também precisa ser manual. Defina o DNS abaixo e aplique antes.", "warn");
                return;
            }
        }

        var before = adapter.Dhcp ? "automático (DHCP)" : $"{adapter.Ipv4}/{adapter.PrefixLength} · gateway {adapter.Gateway ?? "nenhum"}";
        var after = config is null ? "automático (DHCP)" : $"{config.Address} · máscara {IpMask.Trim()} · gateway {config.Gateway ?? "nenhum"}";
        var remote = Environment.GetEnvironmentVariable("SESSIONNAME")?.StartsWith("RDP-", StringComparison.OrdinalIgnoreCase) == true
            ? "\n\nVocê está numa conexão remota: se o IP mudar, a conexão pode cair."
            : string.Empty;
        var confirm = System.Windows.MessageBox.Show(
            $"Alterar o IP de \"{adapter.Alias}\"?\n\nAntes: {before}\nDepois: {after}\n\nO IP anterior fica salvo e pode ser desfeito.{remote}",
            "WinForge Setup Center", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Warning);
        if (confirm != System.Windows.MessageBoxResult.Yes)
        {
            return;
        }

        IsNetworkBusy = true;
        await Queue.EnsureRestorePointAsync("alterar o IP").ConfigureAwait(true);
        try
        {
            var snapshot = new IpSnapshot(adapter.InterfaceIndex, adapter.Alias, adapter.Dhcp, adapter.Ipv4, adapter.PrefixLength, adapter.Gateway, DateTime.UtcNow);
            await NetworkJson.SaveIpSnapshotAsync(IpSnapshotPath, snapshot, CancellationToken.None).ConfigureAwait(true);
            IpSnapshot = snapshot;
            await _network!.SetIpv4Async(adapter.InterfaceIndex, config, CancellationToken.None).ConfigureAwait(true);
            var test = config?.Gateway is { } gw ? await PingAsync(gw).ConfigureAwait(true) : string.Empty;
            ShowIp($"IP alterado para {after}. {test}".Trim(), "ok");
        }
        catch (Exception ex) when (ex is InvalidOperationException or TimeoutException or IOException or ArgumentException)
        {
            ShowIp(ex.Message, "error");
        }
        finally
        {
            IsNetworkBusy = false;
        }

        await ReloadNetworkAsync().ConfigureAwait(true);
    }

    private bool CanUndoIp() => !IsNetworkBusy && IpSnapshot is not null;

    [RelayCommand(CanExecute = nameof(CanUndoIp))]
    private async Task UndoIpAsync()
    {
        if (IpSnapshot is not { } s)
        {
            return;
        }

        IsNetworkBusy = true;
        try
        {
            var previous = s.WasDhcp || s.Address is null || s.PrefixLength is null ? null : new Ipv4Static(s.Address, s.PrefixLength.Value, s.Gateway);
            await _network!.SetIpv4Async(s.InterfaceIndex, previous, CancellationToken.None).ConfigureAwait(true);
            File.Delete(IpSnapshotPath);
            IpSnapshot = null;
            ShowIp($"IP de \"{s.Alias}\" voltou ao que era antes.", "ok");
        }
        catch (Exception ex) when (ex is InvalidOperationException or TimeoutException or IOException or ArgumentException)
        {
            ShowIp("Não foi possível desfazer: " + ex.Message, "error");
        }
        finally
        {
            IsNetworkBusy = false;
        }

        await ReloadNetworkAsync().ConfigureAwait(true);
    }

    private bool CanRename() => !IsRenaming;

    [RelayCommand(CanExecute = nameof(CanRename))]
    private async Task RenameComputerAsync()
    {
        EnsureServices();
        var name = NewComputerName.Trim();
        var errors = ProjectValidator.CheckComputerName(name);
        if (errors.Count > 0)
        {
            ShowRename(string.Join(" ", errors), "error");
            return;
        }

        string? account = null;
        if (IsDomainJoined)
        {
            if (string.IsNullOrWhiteSpace(RenameAccount) || RenamePassword.Length == 0)
            {
                ShowRename("No domínio, informe uma conta com permissão e a senha.", "error");
                return;
            }

            var domain = MembershipText.Replace("Domínio", string.Empty, StringComparison.Ordinal).Trim();
            account = DomainInput.NormalizeAccount(RenameAccount, domain);
        }

        var confirm = System.Windows.MessageBox.Show($"Trocar o nome do computador para {name}?\n\nO novo nome vale depois de reiniciar.",
            "WinForge Setup Center", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Question);
        if (confirm != System.Windows.MessageBoxResult.Yes)
        {
            return;
        }

        IsRenaming = true;
        await Queue.EnsureRestorePointAsync("trocar o nome do computador").ConfigureAwait(true);
        try
        {
            var result = await _system!.RenameComputerAsync(name, account, account is null ? null : RenamePassword, CancellationToken.None).ConfigureAwait(true);
            Renamed = result.Succeeded;
            ShowRename(result.Message, result.Succeeded ? "ok" : "error");
        }
        finally
        {
            RenamePassword = string.Empty;
            IsRenaming = false;
        }
    }

    private static async Task<string> PingAsync(string host)
    {
        try
        {
            using var ping = new Ping();
            var reply = await ping.SendPingAsync(host, 2000).ConfigureAwait(true);
            return reply.Status == IPStatus.Success
                ? $"O gateway {host} respondeu."
                : $"O gateway {host} não respondeu ao ping (pode ser bloqueio; não significa sem rede).";
        }
        catch (PingException)
        {
            return string.Empty;
        }
    }

    private void ShowIp(string message, string kind) =>
        Report("Endereço IP", message, kind, m => IpMessage = m, k => IpMessageKind = k);

    private void ShowRename(string message, string kind) =>
        Report("Nome do computador", message, kind, m => RenameMessage = m, k => RenameMessageKind = k);
}
