using System.IO;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinForge.Application.Network;
using WinForge.Core.Accounts;
using WinForge.Core.Network;
using WinForge.SetupCenter.Services;
using WinForge.Windows.Accounts;
using WinForge.Windows.Network;

namespace WinForge.SetupCenter.ViewModels;

/// <summary>Usuários locais, unidades de rede, impressoras e a preferência do BitLocker (Setup Center, Etapa 7).</summary>
public sealed partial class PanelViewModel
{
    private ILocalUsers? _users;
    private INetworkDrives? _drives;
    private IPrinters? _printers;
    private bool? _preventEncryptionOverride;

    public ObservableCollection<LocalUserInfo> LocalUsers { get; } = [];

    public ObservableCollection<NetworkDriveInfo> NetworkDrives { get; } = [];

    public ObservableCollection<PrinterInfo> Printers { get; } = [];

    public ObservableCollection<string> PrinterDrivers { get; } = [];

    public ObservableCollection<string> FreeLetters { get; } = [];

    [ObservableProperty] private string _newUserName = string.Empty;

    partial void OnNewUserNameChanged(string value)
    {
        var clean = AccountsValidator.SanitizeUserName(value);
        if (!string.Equals(clean, value, StringComparison.Ordinal))
        {
            NewUserName = clean;
        }
    }
    [ObservableProperty] private string _newUserFullName = string.Empty;
    [ObservableProperty] private string _newUserPassword = string.Empty;
    [ObservableProperty] private string _newUserConfirm = string.Empty;
    [ObservableProperty] private bool _newUserAdmin;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUsersMessage))]
    private string? _usersMessage;

    [ObservableProperty] private string _usersMessageKind = "ok";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateUserCommand), nameof(ToggleAdminCommand), nameof(DeleteUserCommand))]
    private bool _isUsersBusy;

    [ObservableProperty] private string? _driveLetter;
    [ObservableProperty] private string _drivePath = string.Empty;
    [ObservableProperty] private bool _driveReconnect = true;
    [ObservableProperty] private bool _driveOtherUser;
    [ObservableProperty] private string _driveUser = string.Empty;
    [ObservableProperty] private string _drivePassword = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDrivesMessage))]
    private string? _drivesMessage;

    [ObservableProperty] private string _drivesMessageKind = "ok";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PrinterShared))]
    private bool _printerByIp = true;

    [ObservableProperty] private string _printerName = string.Empty;
    [ObservableProperty] private string _printerAddress = string.Empty;
    [ObservableProperty] private string? _printerDriver;
    [ObservableProperty] private string _printerConnection = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPrintersMessage))]
    private string? _printersMessage;

    [ObservableProperty] private string _printersMessageKind = "ok";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(MapDriveCommand), nameof(RemoveDriveCommand), nameof(AddPrinterCommand), nameof(SetDefaultPrinterCommand),
        nameof(TestPrinterCommand), nameof(RemovePrinterCommand))]
    private bool _isSharingBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AllowAutomaticEncryption))]
    private bool _preventAutomaticEncryption;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasEncryptionMessage))]
    private string? _encryptionMessage;

    [ObservableProperty] private string _encryptionMessageKind = "ok";

    public bool HasUsersMessage => UsersMessage is not null;

    public bool HasDrivesMessage => DrivesMessage is not null;

    public bool HasPrintersMessage => PrintersMessage is not null;

    public bool HasEncryptionMessage => EncryptionMessage is not null;

    public bool PrinterShared
    {
        get => !PrinterByIp;
        set => PrinterByIp = !value;
    }

    public bool AllowAutomaticEncryption
    {
        get => !PreventAutomaticEncryption;
        set => PreventAutomaticEncryption = !value;
    }

    public bool EncryptionPolicyManaged => Diagnostics?.BitLocker.PolicyManaged == true;

    public bool EncryptionEditable => !EncryptionPolicyManaged;

    private void EnsureSharingServices()
    {
        _users ??= Queue.IsDemo ? new DemoData.SimulatedUsers(new LocalUsersService()) : new LocalUsersService();
        _drives ??= Queue.IsDemo ? new DemoData.SimulatedDrives(new WindowsNetworkDrives()) : new WindowsNetworkDrives();
        _printers ??= Queue.IsDemo ? new DemoData.SimulatedPrinters(new PowerShellPrinters()) : new PowerShellPrinters();
    }

    private async Task LoadSharingAsync()
    {
        EnsureSharingServices();
        await ReloadUsersAsync().ConfigureAwait(true);
        ReloadDrives();
        await ReloadPrintersAsync().ConfigureAwait(true);
    }

    private async Task ReloadUsersAsync()
    {
        try
        {
            var users = await _users!.ReadAsync(CancellationToken.None).ConfigureAwait(true);
            LocalUsers.Clear();
            foreach (var u in users)
            {
                LocalUsers.Add(u);
            }
        }
        catch (InvalidOperationException ex)
        {
            ShowUsers(ex.Message, "error");
        }
    }

    private bool UsersIdle() => !IsUsersBusy;

    [RelayCommand(CanExecute = nameof(UsersIdle))]
    private async Task CreateUserAsync()
    {
        var errors = LocalUserRules.ValidateNew(LocalUsers, NewUserName, NewUserPassword, NewUserConfirm);
        if (errors.Count > 0)
        {
            ShowUsers(string.Join(" ", errors), "error");
            return;
        }

        IsUsersBusy = true;
        try
        {
            var r = await _users!.CreateAsync(NewUserName.Trim(), NewUserFullName, NewUserPassword, NewUserAdmin, CancellationToken.None).ConfigureAwait(true);
            ShowUsers(r.Message, r.Succeeded ? "ok" : "error");
            if (r.Succeeded)
            {
                NewUserName = string.Empty;
                NewUserFullName = string.Empty;
                NewUserAdmin = false;
            }
        }
        finally
        {
            NewUserPassword = string.Empty;
            NewUserConfirm = string.Empty;
            IsUsersBusy = false;
        }

        await ReloadUsersAsync().ConfigureAwait(true);
    }

    [RelayCommand(CanExecute = nameof(UsersIdle))]
    private async Task ToggleAdminAsync(LocalUserInfo? user)
    {
        if (user is null)
        {
            return;
        }

        if (user.IsAdministrator && LocalUserRules.CanRemoveAdministrator(LocalUsers, user) is { } blocked)
        {
            ShowUsers(blocked, "error");
            return;
        }

        IsUsersBusy = true;
        try
        {
            var r = await _users!.SetAdministratorAsync(user.Name, !user.IsAdministrator, CancellationToken.None).ConfigureAwait(true);
            ShowUsers(r.Message, r.Succeeded ? "ok" : "error");
        }
        finally
        {
            IsUsersBusy = false;
        }

        await ReloadUsersAsync().ConfigureAwait(true);
    }

    [RelayCommand(CanExecute = nameof(UsersIdle))]
    private async Task DeleteUserAsync(LocalUserInfo? user)
    {
        if (user is null)
        {
            return;
        }

        if (LocalUserRules.CanDelete(LocalUsers, user) is { } blocked)
        {
            ShowUsers(blocked, "error");
            return;
        }

        if (!Confirm($"Excluir o usuário {user.Name}?\n\nA conta deixa de existir. A pasta do perfil, se houver, não é apagada."))
        {
            return;
        }

        IsUsersBusy = true;
        try
        {
            var r = await _users!.DeleteAsync(user.Name, CancellationToken.None).ConfigureAwait(true);
            ShowUsers(r.Message, r.Succeeded ? "ok" : "error");
        }
        finally
        {
            IsUsersBusy = false;
        }

        await ReloadUsersAsync().ConfigureAwait(true);
    }

    private void ReloadDrives()
    {
        NetworkDrives.Clear();
        foreach (var d in _drives!.Read())
        {
            NetworkDrives.Add(d);
        }

        var used = DriveInfo.GetDrives().Select(static d => d.Name[..2]).Concat(NetworkDrives.Select(static d => d.Letter)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        FreeLetters.Clear();
        for (var c = 'Z'; c >= 'D'; c--)
        {
            if (!used.Contains($"{c}:"))
            {
                FreeLetters.Add($"{c}:");
            }
        }

        DriveLetter = FreeLetters.FirstOrDefault();
    }

    private bool SharingIdle() => !IsSharingBusy;

    [RelayCommand(CanExecute = nameof(SharingIdle))]
    private async Task MapDriveAsync()
    {
        var error = ShareInput.ValidateLetter(DriveLetter, NetworkDrives.Select(static d => d.Letter))
            ?? ShareInput.ValidateUnc(DrivePath, "rede")
            ?? (DriveOtherUser && string.IsNullOrWhiteSpace(DriveUser) ? "Informe o usuário." : null);
        if (error is not null)
        {
            ShowDrives(error, "error");
            return;
        }

        IsSharingBusy = true;
        try
        {
            var r = await _drives!.MapAsync(DriveLetter!, DrivePath.Trim(), DriveReconnect,
                DriveOtherUser ? DriveUser.Trim() : null, DriveOtherUser ? DrivePassword : null, CancellationToken.None).ConfigureAwait(true);
            ShowDrives(r.Message, r.Succeeded ? "ok" : "error");
            if (r.Succeeded)
            {
                DrivePath = string.Empty;
            }
        }
        finally
        {
            DrivePassword = string.Empty;
            IsSharingBusy = false;
        }

        ReloadDrives();
    }

    [RelayCommand(CanExecute = nameof(SharingIdle))]
    private async Task RemoveDriveAsync(NetworkDriveInfo? drive)
    {
        if (drive is null || !Confirm($"Remover a unidade {drive.Letter} ({drive.Path})?"))
        {
            return;
        }

        IsSharingBusy = true;
        try
        {
            var r = await _drives!.RemoveAsync(drive.Letter, CancellationToken.None).ConfigureAwait(true);
            ShowDrives(r.Message, r.Succeeded ? "ok" : "error");
        }
        finally
        {
            IsSharingBusy = false;
        }

        ReloadDrives();
    }

    private async Task ReloadPrintersAsync()
    {
        try
        {
            var state = await _printers!.ReadAsync(CancellationToken.None).ConfigureAwait(true);
            Printers.Clear();
            foreach (var p in state.Printers)
            {
                Printers.Add(p);
            }

            PrinterDrivers.Clear();
            foreach (var d in state.Drivers)
            {
                PrinterDrivers.Add(d);
            }

            PrinterDriver ??= PrinterDrivers.FirstOrDefault();
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Text.Json.JsonException or TimeoutException)
        {
            ShowPrinters(ex.Message, "error");
        }
    }

    [RelayCommand(CanExecute = nameof(SharingIdle))]
    private async Task AddPrinterAsync()
    {
        string? error;
        Func<Task<SystemChangeResult>> action;
        if (PrinterByIp)
        {
            error = ShareInput.ValidatePrinterName(PrinterName) ?? ShareInput.ValidatePrinterAddress(PrinterAddress)
                ?? (string.IsNullOrEmpty(PrinterDriver) ? "Escolha o driver já instalado neste computador." : null);
            action = () => _printers!.AddIpAsync(PrinterName.Trim(), PrinterAddress.Trim(), PrinterDriver!, CancellationToken.None);
        }
        else
        {
            error = ShareInput.ValidateUnc(PrinterConnection, "impressora");
            action = () => _printers!.AddSharedAsync(PrinterConnection.Trim(), CancellationToken.None);
        }

        if (error is not null)
        {
            ShowPrinters(error, "error");
            return;
        }

        IsSharingBusy = true;
        try
        {
            var r = await action().ConfigureAwait(true);
            ShowPrinters(r.Message, r.Succeeded ? "ok" : "error");
            if (r.Succeeded)
            {
                PrinterName = string.Empty;
                PrinterAddress = string.Empty;
                PrinterConnection = string.Empty;
            }
        }
        finally
        {
            IsSharingBusy = false;
        }

        await ReloadPrintersAsync().ConfigureAwait(true);
    }

    [RelayCommand(CanExecute = nameof(SharingIdle))]
    private Task SetDefaultPrinterAsync(PrinterInfo? printer) =>
        PrinterAction(printer, p => _printers!.SetDefaultAsync(p.Name, CancellationToken.None), reload: true);

    [RelayCommand(CanExecute = nameof(SharingIdle))]
    private Task TestPrinterAsync(PrinterInfo? printer) =>
        PrinterAction(printer, p => _printers!.PrintTestPageAsync(p.Name, CancellationToken.None), reload: false);

    [RelayCommand(CanExecute = nameof(SharingIdle))]
    private Task RemovePrinterAsync(PrinterInfo? printer) =>
        printer is null || !Confirm($"Remover a impressora {printer.Name}?")
            ? Task.CompletedTask
            : PrinterAction(printer, p => _printers!.RemoveAsync(p.Name, CancellationToken.None), reload: true);

    private async Task PrinterAction(PrinterInfo? printer, Func<PrinterInfo, Task<SystemChangeResult>> action, bool reload)
    {
        if (printer is null)
        {
            return;
        }

        IsSharingBusy = true;
        try
        {
            var r = await action(printer).ConfigureAwait(true);
            ShowPrinters(r.Message, r.Succeeded ? "ok" : "error");
        }
        finally
        {
            IsSharingBusy = false;
        }

        if (reload)
        {
            await ReloadPrintersAsync().ConfigureAwait(true);
        }
    }

    /// <summary>Preferência para o futuro; não criptografa nem descriptografa volumes.</summary>
    [RelayCommand]
    private void ApplyEncryptionPreference()
    {
        if (EncryptionPolicyManaged)
        {
            ShowEncryption("Há uma política da organização para o BitLocker: a preferência não é alterada pelo WinForge.", "warn");
            return;
        }

        if (!PreventAutomaticEncryption
            && !Confirm("Voltar ao padrão do Windows?\n\nO Windows poderá criptografar o disco sozinho no futuro (criptografia de dispositivo). Guarde a chave de recuperação da conta Microsoft se isso acontecer."))
        {
            return;
        }

        var r = Queue.IsDemo
            ? new SystemChangeResult(true, 0, PreventAutomaticEncryption ? "Simulado: criptografia automática impedida." : "Simulado: padrão do Windows.")
            : AutomaticEncryption.Set(PreventAutomaticEncryption);
        if (r.Succeeded)
        {
            _preventEncryptionOverride = PreventAutomaticEncryption;
            OnPropertyChanged(nameof(BitLockerPreferenceText));
        }

        ShowEncryption(r.Message, r.Succeeded ? "ok" : "error");
    }

    private void LoadEncryptionPreference() =>
        PreventAutomaticEncryption = _preventEncryptionOverride ?? Diagnostics?.BitLocker.AutomaticEncryptionPrevented == true;

    private static bool Confirm(string message) =>
        System.Windows.MessageBox.Show(message, "WinForge Setup Center", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Question)
            == System.Windows.MessageBoxResult.Yes;

    private void ShowUsers(string message, string kind) =>
        Report("Usuários", message, kind, m => UsersMessage = m, k => UsersMessageKind = k);

    private void ShowDrives(string message, string kind) =>
        Report("Unidades de rede", message, kind, m => DrivesMessage = m, k => DrivesMessageKind = k);

    private void ShowPrinters(string message, string kind) =>
        Report("Impressoras", message, kind, m => PrintersMessage = m, k => PrintersMessageKind = k);

    private void ShowEncryption(string message, string kind) =>
        Report("BitLocker", message, kind, m => EncryptionMessage = m, k => EncryptionMessageKind = k);
}
