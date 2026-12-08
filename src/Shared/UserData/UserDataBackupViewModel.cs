using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using WinForge.Application.UserData;
using WinForge.Core.UserData;
using WinForge.Windows.Network;
using WinForge.Windows.Shell;

namespace WinForge.UserDataBackup;

/// <summary>Item que pode entrar no backup de dados, com o tamanho calculado depois.</summary>
public sealed partial class UserDataRow(UserDataSource source) : ObservableObject
{
    [ObservableProperty]
    private bool _isSelected = true;

    [ObservableProperty]
    private string _sizeText = "calculando…";

    public UserDataSource Source { get; } = source;

    public long Bytes { get; set; }

    public string Label => Source.Label;
}

/// <summary>
/// Backup dos dados do usuário antes de formatar: pastas, favoritos dos navegadores e .pst do Outlook.
/// Só copia; nada deste computador é alterado. Senhas não entram (ficam cifradas pela conta do Windows).
/// Usado no Studio (etapa Dados do usuário) e no WinForge Drivers; a restauração fica no Setup Center.
/// </summary>
public sealed partial class UserDataBackupViewModel(bool demo, Action<string, string> toast) : ObservableObject
{
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ScanCommand), nameof(BackupCommand))]
    private bool _isBusy;

    [ObservableProperty]
    private bool _isCopying;

    [ObservableProperty]
    private double _percent;

    [ObservableProperty]
    private string _progressText = string.Empty;

    [ObservableProperty]
    private string _summary = "Clique em Procurar dados";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BackupCommand))]
    private string? _destination = demo ? @"E:\Backups" : null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    private string? _message;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MessageSeverity))]
    private string _messageKind = "error";

    /// <summary>Gravidade para o InfoBar do Studio ("Error", "Warning", "Success").</summary>
    public string MessageSeverity => MessageKind switch
    {
        "warn" => "Warning",
        "error" => "Error",
        _ => "Success",
    };

    public ObservableCollection<UserDataRow> Rows { get; } = [];

    public bool HasRows => Rows.Count > 0;

    public bool HasMessage => Message is not null;

    private bool Idle() => !IsBusy;

    [RelayCommand(CanExecute = nameof(Idle))]
    private async Task ScanAsync()
    {
        IsBusy = true;
        Message = null;
        Rows.Clear();
        try
        {
            var sources = demo ? DemoSources() : [.. await Task.Run(() => UserDataScanner.Find(UserDataPaths.ForCurrentUser(KnownFolders.Downloads()))).ConfigureAwait(true),
                .. await PrinterSourcesAsync().ConfigureAwait(true)];
            foreach (var source in sources)
            {
                var row = new UserDataRow(source);
                row.PropertyChanged += (_, _) => UpdateSummary();
                Rows.Add(row);
            }

            OnPropertyChanged(nameof(HasRows));
            UpdateSummary();
            foreach (var row in Rows)
            {
                var size = demo
                    ? new UserDataSize(DemoSize(row.Source.Id), 10)
                    : await Task.Run(() => UserDataScanner.Measure(row.Source, CancellationToken.None)).ConfigureAwait(true);
                row.Bytes = size.Bytes;
                row.SizeText = row.Source.Kind == UserDataKind.Printer
                    ? (size.Files > 0 ? $"Driver · {UserDataCatalog.FormatSize(size.Bytes)}" : "Driver do Windows ou do servidor")
                        + (row.Source.Printer?.IsDefault == true ? " · Padrão" : string.Empty)
                    : $"{UserDataCatalog.FormatSize(size.Bytes)} · {size.Files} arquivos";
                UpdateSummary();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Show(ex.Message, "error");
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Impressoras instaladas (sem as virtuais). Sem o serviço de impressão, a busca segue sem elas.</summary>
    private static async Task<IReadOnlyList<UserDataSource>> PrinterSourcesAsync()
    {
        try
        {
            var found = await PowerShellPrinters.ReadForBackupAsync(CancellationToken.None).ConfigureAwait(true);
            return [.. found.Select(PrinterBackupRules.ToSource).OfType<UserDataSource>().OrderBy(static s => s.Label, StringComparer.CurrentCultureIgnoreCase)];
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Text.Json.JsonException or TimeoutException or System.ComponentModel.Win32Exception)
        {
            return [];
        }
    }

    [RelayCommand]
    private void SelectAll(string? value)
    {
        foreach (var row in Rows)
        {
            row.IsSelected = value != "none";
        }
    }

    [RelayCommand]
    private void ChooseDestination()
    {
        var dialog = new OpenFolderDialog { Title = "Escolha onde salvar (de preferência um disco externo)" };
        if (dialog.ShowDialog() == true)
        {
            Destination = dialog.FolderName;
        }
    }

    private void UpdateSummary()
    {
        var selected = Rows.Where(static r => r.IsSelected).ToList();
        Summary = Rows.Count == 0
            ? "Nenhum dado encontrado"
            : $"{selected.Count} de {Rows.Count} itens marcados · {UserDataCatalog.FormatSize(selected.Sum(static r => r.Bytes))}";
        var open = selected
            .Select(static r => r.Source.Kind == UserDataKind.OutlookData ? ("outlook", "Outlook") : UserDataCatalog.Browser(r.Source.BrowserId) is { } b ? (b.ProcessName, b.Name) : (null, null))
            .Where(static p => p.Item1 is not null && (p.Item1 == "firefox" || p.Item1 == "outlook"))
            .Distinct()
            .Where(p => !demo && UserDataRestoreService.IsRunning(p.Item1!))
            .Select(static p => p.Item2)
            .ToList();
        if (open.Count > 0)
        {
            Show($"Feche {string.Join(" e ", open)} antes do backup: com o programa aberto, os arquivos dele podem não ser copiados", "warn");
        }
        else if (MessageKind == "warn" && Message?.StartsWith("Feche", StringComparison.Ordinal) == true)
        {
            Message = null;
        }

        BackupCommand.NotifyCanExecuteChanged();
    }

    private bool CanBackup() => !IsBusy && Destination is not null && Rows.Any(static r => r.IsSelected);

    [RelayCommand(CanExecute = nameof(CanBackup))]
    private async Task BackupAsync()
    {
        var sources = Rows.Where(static r => r.IsSelected).Select(static r => r.Source).ToList();
        var target = Path.Combine(Destination!, UserDataCatalog.SuggestBackupFolderName(Environment.UserName, Environment.MachineName, DateTime.Now));
        IsBusy = true;
        IsCopying = true;
        Message = null;
        Percent = 0;
        var progress = new Progress<UserDataProgress>(p =>
        {
            Percent = p.Percent;
            ProgressText = $"{p.Label} · {UserDataCatalog.FormatSize(p.CopiedBytes)} de {UserDataCatalog.FormatSize(p.TotalBytes)}";
        });
        try
        {
            if (demo)
            {
                await SimulateAsync(sources, progress).ConfigureAwait(true);
                toast("Backup concluído (demonstração)", "Nada foi copiado");
                return;
            }

            var manifest = await Task.Run(() => UserDataBackupService.BackupAsync(sources, target, Environment.MachineName, Environment.UserName,
                DateTime.UtcNow, progress, CancellationToken.None)).ConfigureAwait(true);
            var skipped = manifest.Items.Sum(static i => i.Skipped);
            if (skipped > 0)
            {
                Show($"{skipped} arquivos não puderam ser copiados (em uso, sem permissão ou só na nuvem). A lista está em {Path.Combine(target, UserDataManifest.SkippedFileName)}", "warn");
            }

            toast("Backup dos dados concluído", $"{UserDataCatalog.FormatSize(manifest.TotalBytes)} salvos em {target}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Show(ex.Message, "error");
        }
        finally
        {
            IsBusy = false;
            IsCopying = false;
        }
    }

    private void Show(string message, string kind)
    {
        MessageKind = kind;
        Message = message;
    }

    private static async Task SimulateAsync(IReadOnlyList<UserDataSource> sources, IProgress<UserDataProgress> progress)
    {
        var total = sources.Sum(static s => DemoSize(s.Id));
        long done = 0;
        foreach (var source in sources)
        {
            for (var step = 1; step <= 5; step++)
            {
                await Task.Delay(120).ConfigureAwait(true);
                progress.Report(new UserDataProgress(source.Label, done + (DemoSize(source.Id) * step / 5), total));
            }

            done += DemoSize(source.Id);
        }
    }

    private static long DemoSize(string id) => id switch
    {
        "folder.documents" => 3_400_000_000,
        "folder.pictures" => 12_800_000_000,
        "folder.desktop" => 640_000_000,
        "folder.downloads" => 5_100_000_000,
        "outlook.pst" => 2_300_000_000,
        _ when id.StartsWith("printer", StringComparison.Ordinal) => 48_000_000,
        _ when id.StartsWith("bookmarks", StringComparison.Ordinal) => 180_000,
        _ => 900_000_000,
    };

    private static List<UserDataSource> DemoSources() =>
    [
        .. UserDataCatalog.Folders.Select(static f => new UserDataSource(f.Id, UserDataKind.Folder, f.Label, @"C:\Users\Cliente\" + f.Id)),
        new("bookmarks.chrome.Default", UserDataKind.Bookmarks, "Favoritos — Google Chrome", "demo", "chrome", "Default"),
        new("bookmarks.edge.Default", UserDataKind.Bookmarks, "Favoritos — Microsoft Edge", "demo", "edge", "Default"),
        new("bookmarks.firefox.x", UserDataKind.Bookmarks, "Favoritos — Mozilla Firefox", "demo", "firefox", "x"),
        new("outlook.pst", UserDataKind.OutlookData, "Arquivos de dados do Outlook (.pst)", "demo"),
        PrinterBackupRules.ToSource(new PrinterFound("HP LaserJet Escritório", "HP Universal Printing PCL 6", "IP_192.168.0.50", "192.168.0.50", false, true,
            @"C:\Windows\System32\DriverStore\FileRepository\hpcu270u.inf_amd64_1\hpcu270u.inf"))!,
        PrinterBackupRules.ToSource(new PrinterFound("Epson L3250", "EPSON L3250 Series", "USB001", null, false, false,
            @"C:\Windows\System32\DriverStore\FileRepository\e_jf1ere.inf_amd64_1\e_jf1ere.inf"))!,
    ];
}
