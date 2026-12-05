using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using WinForge.Application.Drivers;
using WinForge.Core.Drivers;
using WinForge.Core.Licensing;
using WinForge.Windows.Drivers;
using WinForge.Windows.Security;
using Wpf.Ui;
using Wpf.Ui.Controls;
using WinForge.Core.Text;

namespace WinForge.Drivers.ViewModels;

public sealed partial class DriverRow(DriverInfo info) : ObservableObject
{
    [ObservableProperty]
    private bool _isSelected = true;

    public DriverInfo Info { get; } = info;

    public string Name => Info.Devices.Count switch
    {
        0 => Info.PublishedName,
        1 => Info.Devices[0],
        _ => $"{Info.Devices[0]} (+{Info.Devices.Count - 1})",
    };

    public string Details => $"{DriverClassNames.Display(Info.ClassName)} · {Info.Provider} · versão {Info.Version}";
}

public sealed record RestoreRow(string Name, string Status, string Kind);

/// <summary>
/// Ferramenta avulsa de drivers (ADR-0009): faz backup dos drivers de terceiros deste computador
/// e instala os drivers de um backup do WinForge. Nenhum download; pacote alterado não é instalado.
/// </summary>
public sealed partial class DriversToolViewModel(bool demo, ISnackbarService snackbar) : ObservableObject
{
    private DriverInventory? _inventory;
    private DriverBackupManifest? _backup;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ListCommand), nameof(BackupCommand), nameof(ChooseBackupCommand), nameof(InstallCommand))]
    private bool _isBusy;

    [ObservableProperty] private bool _isListing;

    [ObservableProperty] private bool _isBackingUp;

    [ObservableProperty] private string _inventoryText = "Clique em Listar drivers para ver os drivers de terceiros deste computador";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BackupCommand))]
    private string? _destination;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBackupMessage))]
    private string? _backupMessage;

    [ObservableProperty] private string _backupMessageKind = "error";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSourceBackup), nameof(ShowSourceText))]
    private string? _sourceFolder;

    [ObservableProperty] private string _sourceText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSameModel))]
    private bool _isOtherModel;

    /// <summary>Backup escolhido quando a pasta tem vários (pré-selecionado: o deste computador).</summary>
    [ObservableProperty]
    private DriverBackupEntry? _selectedSourceBackup;

    public ObservableCollection<DriverBackupEntry> SourceBackups { get; } = [];

    public bool HasManySourceBackups => SourceBackups.Count > 1;

    public bool ShowSourceText => HasSourceBackup && !HasManySourceBackups;

    public bool IsSameModel => !IsOtherModel;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(InstallCommand))]
    private bool _confirmOtherModel;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasInstallMessage))]
    private string? _installMessage;

    [ObservableProperty] private string _installMessageKind = "error";

    public bool IsDemo { get; } = demo;

    [ObservableProperty] private string _oemKeyText = "Verificando…";

    [ObservableProperty] private string _oemKeyAdvice = string.Empty;

    /// <summary>Chave do Windows gravada na placa-mãe: só a edição e o final. A chave inteira nunca aparece.</summary>
    public async Task LoadOemKeyAsync()
    {
        OemKeyInfo key;
        string? installed;
        if (IsDemo)
        {
            (key, installed) = (new OemKeyInfo("3V66T", "Professional"), "Professional");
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
                OemKeyText = "Não foi possível verificar";
                OemKeyAdvice = ex.Message;
                return;
            }
        }

        OemKeyText = OemKeyRules.Describe(key);
        OemKeyAdvice = OemKeyRules.Advice(key, installed);
    }

    private UserDataBackupViewModel? _userData;

    /// <summary>Backup dos dados do usuário (pastas, favoritos, Outlook) antes de formatar.</summary>
    public UserDataBackupViewModel UserData => _userData ??= new UserDataBackupViewModel(IsDemo, Toast);

    public ObservableCollection<DriverRow> Drivers { get; } = [];

    public ObservableCollection<RestoreRow> Results { get; } = [];

    public bool HasDrivers => Drivers.Count > 0;

    public bool HasSourceBackup => SourceFolder is not null && _backup is not null;

    public bool HasBackupMessage => BackupMessage is not null;

    public bool HasInstallMessage => InstallMessage is not null;

    public string ThisComputer { get; } = ReadThisComputer();

    private static string ReadThisComputer()
    {
        var (manufacturer, model) = ComputerModel.Read();
        return DriverModelMatch.DisplayName(manufacturer, model);
    }

    private bool Idle() => !IsBusy;

    [RelayCommand(CanExecute = nameof(Idle))]
    private async Task ListAsync()
    {
        IsBusy = true;
        IsListing = true;
        try
        {
            _inventory = await DriverInventoryService.ListAsync(CancellationToken.None).ConfigureAwait(true);
            Drivers.Clear();
            foreach (var d in _inventory.Drivers)
            {
                var row = new DriverRow(d);
                row.PropertyChanged += (_, _) => BackupCommand.NotifyCanExecuteChanged();
                Drivers.Add(row);
            }

            InventoryText = $"{DriverModelMatch.DisplayName(_inventory.Manufacturer, _inventory.Model)} · {Plural.Count(Drivers.Count, "driver de terceiros em uso", "drivers de terceiros em uso")}";
            OnPropertyChanged(nameof(HasDrivers));
            BackupCommand.NotifyCanExecuteChanged();
        }
        catch (Exception ex) when (ex is InvalidOperationException or TimeoutException or System.Text.Json.JsonException)
        {
            ShowBackup(ex.Message, "error");
        }
        finally
        {
            IsBusy = false;
            IsListing = false;
        }
    }

    [RelayCommand]
    private void SelectAll(string? value)
    {
        foreach (var row in Drivers)
        {
            row.IsSelected = value != "none";
        }
    }

    [RelayCommand]
    private void ChooseDestination()
    {
        var dialog = new OpenFolderDialog { Title = "Escolher onde salvar o backup dos drivers" };
        if (dialog.ShowDialog() == true)
        {
            Destination = dialog.FolderName;
        }
    }

    private bool CanBackup() => !IsBusy && Destination is not null && _inventory is not null && Drivers.Any(static d => d.IsSelected);

    [RelayCommand(CanExecute = nameof(CanBackup))]
    private async Task BackupAsync()
    {
        var selected = Drivers.Where(static d => d.IsSelected).Select(static d => d.Info.PublishedName).ToList();
        var target = Path.Combine(Destination!, DriverBackupFiles.SuggestFolderName(_inventory!.Model, DateTime.Now));
        IsBusy = true;
        IsBackingUp = true;
        try
        {
            var exported = await DriverExportService.ExportAsync(target, selected, CancellationToken.None).ConfigureAwait(true);
            var manifest = await DriverBackupFiles.WriteManifestAsync(target, _inventory, exported, DateTime.UtcNow, CancellationToken.None).ConfigureAwait(true);
            var failed = selected.Count - manifest.Packages.Count;
            if (failed > 0)
            {
                ShowBackup($"{failed} de {selected.Count} drivers não foram exportados. Os demais estão em {target}", "warn");
            }
            else
            {
                ShowBackup($"{Plural.Count(manifest.Packages.Count, "driver salvo", "drivers salvos")} em {target}", "ok");
            }
        }
        catch (OperationCanceledException)
        {
            ShowBackup("A permissão de administrador não foi concedida. Nada foi exportado", "warn");
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or System.Text.Json.JsonException or ArgumentException)
        {
            ShowBackup(ex.Message, "error");
        }
        finally
        {
            IsBusy = false;
            IsBackingUp = false;
        }
    }

    [RelayCommand(CanExecute = nameof(Idle))]
    private async Task ChooseBackupAsync()
    {
        var dialog = new OpenFolderDialog { Title = "Escolher um backup de drivers do WinForge (ou a pasta com vários)" };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        IReadOnlyList<DriverBackupEntry> found;
        try
        {
            found = await DriverBackupFiles.FindAsync(dialog.FolderName, CancellationToken.None).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            ShowInstall("Não é um backup válido: " + ex.Message, "error");
            return;
        }

        if (found.Count == 0)
        {
            ShowInstall($"Nenhum backup do WinForge nesta pasta nem nas subpastas (falta {DriverBackupManifest.FileName})", "error");
            return;
        }

        SourceBackups.Clear();
        foreach (var entry in found)
        {
            SourceBackups.Add(entry);
        }

        OnPropertyChanged(nameof(HasManySourceBackups));
        var (manufacturer, model) = ComputerModel.Read();
        var pick = found[DriverModelMatch.Pick(found, manufacturer, model)];
        if (pick == SelectedSourceBackup)
        {
            await LoadSourceAsync(pick).ConfigureAwait(true);
        }
        else
        {
            SelectedSourceBackup = pick;
        }
    }

    partial void OnSelectedSourceBackupChanged(DriverBackupEntry? value)
    {
        if (value is not null)
        {
            _ = LoadSourceAsync(value);
        }
    }

    /// <summary>Confere o backup escolhido (SHA-256 de cada arquivo) e compara o modelo com este computador.</summary>
    private async Task LoadSourceAsync(DriverBackupEntry entry)
    {
        IsBusy = true;
        Results.Clear();
        _backup = null;
        SourceFolder = null;
        InstallMessage = null;
        try
        {
            var check = await DriverBackupFiles.VerifyAsync(entry.Folder, CancellationToken.None).ConfigureAwait(true);
            if (!check.IsValid)
            {
                ShowInstall(string.Join(Environment.NewLine, check.Problems.Take(5)), "error");
                return;
            }

            _backup = check.Manifest;
            var (manufacturer, model) = ComputerModel.Read();
            IsOtherModel = !DriverModelMatch.SameComputer(_backup, manufacturer, model);
            ConfirmOtherModel = false;
            SourceText = entry.Label;
            SourceFolder = entry.Folder;
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            ShowInstall("Não é um backup válido: " + ex.Message, "error");
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(HasSourceBackup));
            OnPropertyChanged(nameof(ShowSourceText));
            InstallCommand.NotifyCanExecuteChanged();
        }
    }

    private bool CanInstall() => !IsBusy && _backup is not null && (!IsOtherModel || ConfirmOtherModel);

    [RelayCommand(CanExecute = nameof(CanInstall))]
    private async Task InstallAsync()
    {
        IsBusy = true;
        Results.Clear();
        try
        {
            IDriverInstaller installer = IsDemo ? new SimulatedInstaller() : new PnputilDriverInstaller();
            var progress = new Progress<DriverRestoreResult>(r =>
            {
                var devices = _backup!.Packages.FirstOrDefault(p => p.PublishedName == r.PublishedName)?.Devices;
                var name = devices is { Count: > 0 } ? devices[0] : r.PublishedName;
                var kind = r.Status switch
                {
                    DriverRestoreStatus.Installed => "ok",
                    DriverRestoreStatus.RebootRequired => "warn",
                    DriverRestoreStatus.NotNeeded => "muted",
                    _ => "error",
                };
                Results.Add(new RestoreRow(name, DriverRestoreService.StatusLabel(r.Status) + (r.Message is { Length: > 0 } m ? $" — {m}" : string.Empty), kind));
            });
            var results = await DriverRestoreService.RestoreAsync(SourceFolder!, _backup!, installer, progress, CancellationToken.None).ConfigureAwait(true);
            var ok = results.Count(static r => r.Status is DriverRestoreStatus.Installed or DriverRestoreStatus.RebootRequired or DriverRestoreStatus.NotNeeded);
            var reboot = results.Any(static r => r.Status == DriverRestoreStatus.RebootRequired);
            ShowInstall($"{ok} de {results.Count} pacotes concluídos" + (reboot ? ". Reinicie o computador para concluir" : string.Empty), ok == results.Count ? "ok" : "warn");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void ShowBackup(string message, string kind)
    {
        if (kind == "ok")
        {
            BackupMessage = null;
            Toast("Backup concluído", message);
        }
        else
        {
            BackupMessageKind = kind;
            BackupMessage = message;
        }
    }

    private void ShowInstall(string message, string kind)
    {
        if (kind == "ok")
        {
            InstallMessage = null;
            Toast("Drivers instalados", message);
        }
        else
        {
            InstallMessageKind = kind;
            InstallMessage = message;
        }
    }

    private void Toast(string title, string message) =>
        snackbar.Show(title, message, ControlAppearance.Secondary, new SymbolIcon(SymbolRegular.CheckmarkCircle24) { Filled = true }, TimeSpan.FromSeconds(5));

    /// <summary>Demonstração: nenhum driver é instalado neste computador.</summary>
    private sealed class SimulatedInstaller : IDriverInstaller
    {
        private int _calls;

        public async Task<(int ExitCode, string Output)> AddAsync(string packageFolder, CancellationToken cancellationToken)
        {
            await Task.Delay(500, cancellationToken).ConfigureAwait(false);
            return (_calls++ % 3 == 1 ? 3010 : 0, "simulado");
        }
    }
}
