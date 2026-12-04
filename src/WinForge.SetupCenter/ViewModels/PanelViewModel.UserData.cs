using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using WinForge.Application.UserData;
using WinForge.Core.UserData;
using WinForge.SetupCenter.Services;
using WinForge.Windows.Shell;

namespace WinForge.SetupCenter.ViewModels;

/// <summary>Item de um backup de dados; começa desmarcado (só restaura o que for escolhido).</summary>
public sealed partial class UserDataRestoreRow(UserDataItem item) : ObservableObject
{
    [ObservableProperty]
    private bool _isSelected;

    public UserDataItem Item { get; } = item;

    public string Label => Item.Label;

    public string Details => Item.Kind == UserDataKind.Printer
        ? (Item.Files > 0 ? $"Driver salvo · {UserDataCatalog.FormatSize(Item.Bytes)}" : "Driver do Windows ou do servidor")
            + (Item.Printer?.IsDefault == true ? " · Padrão" : string.Empty)
        : Item.Skipped > 0
        ? $"{UserDataCatalog.FormatSize(Item.Bytes)} · {Item.Files} arquivos · {Item.Skipped} não copiados no backup"
        : $"{UserDataCatalog.FormatSize(Item.Bytes)} · {Item.Files} arquivos";
}

/// <summary>
/// Dados do usuário: restaura o backup feito no WinForge Drivers antes de formatar. Mostra o que foi salvo e só
/// restaura o que for marcado. Nunca substitui arquivos que já existem.
/// </summary>
public sealed partial class PanelViewModel
{
    private string? _dataBackupFolder;
    private UserDataManifest? _dataManifest;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ChooseDataBackupCommand), nameof(RestoreDataCommand))]
    private bool _isRestoringData;

    [ObservableProperty]
    private double _dataPercent;

    [ObservableProperty]
    private string _dataProgressText = string.Empty;

    [ObservableProperty]
    private string _dataBackupText = "Escolha a pasta do backup (no disco externo ou pendrive onde ele foi salvo)";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDataMessage))]
    private string? _dataMessage;

    public bool IsData => SelectedSection.Key == "data";

    public ObservableCollection<UserDataRestoreRow> DataRows { get; } = [];

    public ObservableCollection<SettingCheckRow> DataResults { get; } = [];

    public bool HasDataRows => DataRows.Count > 0;

    public bool HasDataMessage => DataMessage is not null;

    [RelayCommand(CanExecute = nameof(CanChooseDataBackup))]
    private async Task ChooseDataBackupAsync()
    {
        DataMessage = null;
        (string Folder, UserDataManifest Manifest)? found;
        if (Queue.IsDemo)
        {
            found = (@"E:\Dados Cliente PC-ANTIGO 2026-12-04 1530", DemoData.UserDataBackup);
        }
        else
        {
            var dialog = new OpenFolderDialog { Title = "Escolher o backup dos dados (pasta criada pelo WinForge Drivers)" };
            if (dialog.ShowDialog() != true)
            {
                return;
            }

            try
            {
                found = await UserDataBackupService.FindAsync(dialog.FolderName, CancellationToken.None).ConfigureAwait(true);
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
            {
                DataMessage = "Não é um backup válido: " + ex.Message;
                return;
            }
        }

        if (found is null)
        {
            DataMessage = $"Nenhum backup de dados nesta pasta nem nas subpastas (falta {UserDataManifest.FileName})";
            return;
        }

        (_dataBackupFolder, _dataManifest) = found.Value;
        DataRows.Clear();
        DataResults.Clear();
        foreach (var item in _dataManifest.Items)
        {
            var row = new UserDataRestoreRow(item);
            row.PropertyChanged += (_, _) => RestoreDataCommand.NotifyCanExecuteChanged();
            DataRows.Add(row);
        }

        DataBackupText = $"Backup de {_dataManifest.UserName} no computador {_dataManifest.ComputerName}, feito em {_dataManifest.CreatedUtc.ToLocalTime():dd/MM/yyyy HH:mm} · {UserDataCatalog.FormatSize(_dataManifest.TotalBytes)}";
        OnPropertyChanged(nameof(HasDataRows));
        RestoreDataCommand.NotifyCanExecuteChanged();
    }

    private bool CanChooseDataBackup() => !IsRestoringData;

    [RelayCommand]
    private void SelectAllData(string? value)
    {
        foreach (var row in DataRows)
        {
            row.IsSelected = value != "none";
        }
    }

    private bool CanRestoreData() => !IsRestoringData && _dataManifest is not null && DataRows.Any(static r => r.IsSelected);

    [RelayCommand(CanExecute = nameof(CanRestoreData))]
    private async Task RestoreDataAsync()
    {
        var ids = DataRows.Where(static r => r.IsSelected).Select(static r => r.Item.Id).ToList();
        IsRestoringData = true;
        DataMessage = null;
        DataResults.Clear();
        DataPercent = 0;
        var progress = new Progress<UserDataProgress>(p =>
        {
            DataPercent = p.Percent;
            DataProgressText = $"{p.Label} · {UserDataCatalog.FormatSize(p.CopiedBytes)} de {UserDataCatalog.FormatSize(p.TotalBytes)}";
        });
        try
        {
            IReadOnlyList<UserDataRestoreResult> results;
            if (Queue.IsDemo)
            {
                results = await DemoData.SimulateUserDataRestoreAsync(_dataManifest!, ids, progress).ConfigureAwait(true);
            }
            else
            {
                var paths = UserDataPaths.ForCurrentUser(KnownFolders.Downloads());
                var printers = new WinForge.Windows.Network.PowerShellPrinters();
                results = await Task.Run(() => UserDataRestoreService.RestoreAsync(_dataBackupFolder!, _dataManifest!, ids, paths,
                    UserDataRestoreService.IsRunning, progress, CancellationToken.None, printers)).ConfigureAwait(true);
            }

            foreach (var result in results)
            {
                DataResults.Add(new SettingCheckRow(result.Label, result.Kind == "ok" ? "Restaurado" : result.Kind == "warn" ? "Atenção" : "Erro", result.Kind, result.Message));
            }

            var ok = results.Count(static r => r.Kind == "ok");
            _snackbar.Show("Dados restaurados", $"{ok} de {results.Count} itens concluídos", Wpf.Ui.Controls.ControlAppearance.Secondary,
                new Wpf.Ui.Controls.SymbolIcon(Wpf.Ui.Controls.SymbolRegular.CheckmarkCircle24) { Filled = true }, TimeSpan.FromSeconds(5));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            DataMessage = ex.Message;
        }
        finally
        {
            IsRestoringData = false;
        }
    }
}
