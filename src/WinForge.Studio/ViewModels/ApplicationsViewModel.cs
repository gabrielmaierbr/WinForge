using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Net.Http;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinForge.Application.Installers;
using WinForge.Core.Applications;
using WinForge.Core.Validation;
using WinForge.Studio.Controls;
using WinForge.Studio.Services;
using WinForge.Windows.Installers;
using WinForge.Windows.Security;
using Wpf.Ui.Controls;

namespace WinForge.Studio.ViewModels;

/// <summary>
/// Aplicativos: biblioteca (winget download na criação), pasta local e fila única.
/// Nada vem marcado. Nada é executado neste computador.
/// </summary>
public sealed partial class ApplicationsViewModel : ObservableObject, IPageNextGuard
{
    private readonly IToastService _toast;
    private readonly ProjectSession _session;
    private readonly IDialogService _dialogs;
    private readonly PackageFolderImportService _importer;
    private bool _loading;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SelectFolderCommand), nameof(RefreshFolderCommand))]
    private bool _isBusy;

    [ObservableProperty]
    private string? _installerFolder;

    [ObservableProperty]
    private string _folderNotes = string.Empty;

    [ObservableProperty]
    private string _summary = string.Empty;

    /// <summary>"Baixando 2 de 5: Steam…" enquanto a etapa baixa os marcados.</summary>
    [ObservableProperty]
    private string _downloadProgress = string.Empty;

    /// <summary>Itens concluídos e total do lote (barra de progresso no rodapé).</summary>
    [ObservableProperty]
    private int _downloadDone;

    [ObservableProperty]
    private int _downloadTotal = 1;

    /// <summary>Aviso no rodapé depois do lote: hora de adicionar os instaladores da pasta.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFooterHint))]
    private string _footerHint = string.Empty;

    public bool HasFooterHint => FooterHint.Length > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatus))]
    private StatusMessage? _status;

    [ObservableProperty]
    private bool _hasIssues;

    [ObservableProperty]
    private bool _hasRows;

    public ApplicationsViewModel(ProjectSession session, IDialogService dialogs, PackageFolderImportService importer, IToastService toast)
    {
        _toast = toast;
        ArgumentNullException.ThrowIfNull(session);
        _session = session;
        _dialogs = dialogs;
        _importer = importer;
        foreach (var app in AppLibraryCatalog.All)
        {
            var item = new LibraryItemViewModel(app);
            item.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(LibraryItemViewModel.IsSelected))
                {
                    OnPropertyChanged(nameof(NextLabel));
                    OnPropertyChanged(nameof(NextSymbol));
                    if (item.IsWindowsFeature && !_loading)
                    {
                        // Recurso do Windows: marcar já inclui no projeto (sem download nem fila).
                        item.Status = item.IsSelected ? LibraryItemViewModel.FeatureIncludedText : string.Empty;
                        Push();
                    }

                    if (item.IsSelected && !_loading)
                    {
                        FooterHint = string.Empty;
                        ApplyPatchRules(item);
                    }
                }
            };
            Library.Add(item);
        }

        foreach (var category in AppLibraryCatalog.Categories)
        {
            Categories.Add(new LibraryCategoryViewModel(category, [.. Library.Where(i => i.App.Category == category)]));
        }

        session.ProjectReplaced += (_, _) => Load();
        Load();        _ = LoadWebIconsAsync();
    }

    /// <summary>Ícones dos sites (só exibição). Já em cache: carrega sem rede.</summary>
    private async Task LoadWebIconsAsync()
    {
        var tasks = Library.Where(static i => i.App.IconUrl is not null)
            .Select(async item => item.WebIcon = await WebIconService.LoadAsync(item.App.IconUrl!, CancellationToken.None).ConfigureAwait(true));
        await Task.WhenAll(tasks).ConfigureAwait(true);
    }

    public ObservableCollection<LibraryItemViewModel> Library { get; } = [];

    public ObservableCollection<LibraryCategoryViewModel> Categories { get; } = [];

    public ObservableCollection<PackageRowViewModel> Rows { get; } = [];

    public ObservableCollection<ValidationIssue> Issues { get; } = [];

    public bool HasStatus => Status is not null;

    public string CacheFolder { get; } = WingetDownloadService.DefaultCacheRoot;

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task SelectFolderAsync()
    {
        var folder = _dialogs.OpenFolder("Escolher a pasta com os instaladores");
        if (folder is null)
        {
            return;
        }

        InstallerFolder = folder;
        await ImportAsync().ConfigureAwait(true);
    }

    [RelayCommand(CanExecute = nameof(CanRefresh))]
    private Task RefreshFolderAsync() => ImportAsync();

    private bool CanRefresh() => !IsBusy && !string.IsNullOrWhiteSpace(InstallerFolder);

    /// <summary>Marcados que ainda precisam ser baixados (recurso do Windows não baixa nada).</summary>
    private List<LibraryItemViewModel> PendingDownloads() => [.. Library.Where(static i => i.IsSelected && i.CanSelect && !i.IsWindowsFeature)];

    /// <summary>Com marcados pendentes o botão da etapa é "Baixar tudo"; depois do download, "Próxima etapa".</summary>
    public string NextLabel => PendingDownloads().Count > 0 ? "Baixar tudo" : "Próxima etapa";

    public SymbolRegular NextSymbol => PendingDownloads().Count > 0 ? SymbolRegular.ArrowDownload24 : SymbolRegular.ArrowRight24;

    /// <summary>
    /// Botão da etapa. Com marcados: baixa tudo com o winget e fica na tela (o usuário ainda pode
    /// adicionar os instaladores da pasta dele); o botão volta a ser "Próxima etapa". Sem marcados: avança.
    /// </summary>
    public async Task<bool> BeforeNextAsync()
    {
        if (IsBusy)
        {
            return false;
        }

        var pending = PendingDownloads();
        if (pending.Count == 0)
        {
            return true;
        }

        await DownloadAsync(pending).ConfigureAwait(true);
        return false;
    }

    private async Task<bool> DownloadAsync(List<LibraryItemViewModel> pending)
    {
        var failed = false;
        FooterHint = string.Empty;
        DownloadDone = 0;
        DownloadTotal = pending.Count;
        IsBusy = true;
        try
        {
            if (pending.Any(static i => i.App.Direct is null) && !await WingetDownloadService.IsAvailableAsync(CancellationToken.None).ConfigureAwait(true))
            {
                Status = new StatusMessage("winget não encontrado",
                    "Instale o \"Instalador de Aplicativos\" (App Installer) da Microsoft Store para usar a biblioteca.", InfoBarSeverity.Error);
                return false;
            }

            var ok = 0;
            var warnings = new List<string>();
            for (var n = 0; n < pending.Count; n++)
            {
                var item = pending[n];
                DownloadProgress = pending.Count == 1 ? $"Baixando {item.Name}…" : $"Baixando {n + 1} de {pending.Count}: {item.Name}…";
                var done = 0;
                var notes = new List<string>();
                var total = item.App.Direct is null ? item.WingetIds.Count : 1;
                if (item.App.Direct is { } direct)
                {
                    try
                    {
                        var progress = new Progress<string>(message => item.Status = message);
                        var download = await DirectDownloadService.DownloadAsync(item.App.Id, direct, CacheFolder, progress, CancellationToken.None).ConfigureAwait(true);
                        RemoveRowsFor(DirectInstaller.SourceId(item.App.Id));
                        var taken = new HashSet<string>(Rows.Select(static r => r.ToPackage().Id), StringComparer.OrdinalIgnoreCase);
                        AddRow(new PackageRowViewModel(LibraryPackageFactory.CreateDirect(
                            item.App, download.InstallerPath, download.PackageFolder!, download.SizeBytes, direct.Publisher, taken)));
                        done = 1;
                    }
                    catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException
                        or TimeoutException or HttpRequestException or TaskCanceledException)
                    {
                        notes.Add($"{item.Name}: {ex.Message}");
                    }
                }

                for (var i = 0; i < item.WingetIds.Count; i++)
                {
                    var wingetId = item.WingetIds[i];
                    item.Status = item.WingetIds.Count == 1 ? "Baixando…" : $"Baixando {i + 1} de {item.WingetIds.Count}…";
                    try
                    {
                        var download = await WingetDownloadService.DownloadAsync(wingetId, CacheFolder, CancellationToken.None).ConfigureAwait(true);
                        var manifest = WingetManifestReader.Parse(download.ManifestText);
                        if (!LibraryPackageFactory.IsSupported(manifest.InstallerType, item.App))
                        {
                            notes.Add($"{wingetId}: tipo \"{manifest.InstallerType}\" não suportado");
                            continue;
                        }

                        var installerPath = download.InstallerPath;
                        var packageFolder = download.PackageFolder;
                        if (manifest.InstallerType == "zip" && item.App.ZipExecutable is { } zipExe)
                        {
                            (installerPath, packageFolder) = await Task.Run(() => ZipPackage.Extract(download.InstallerPath, zipExe)).ConfigureAwait(true);
                        }

                        var signer = await Task.Run(() => AuthenticodeInspector.GetValidSigner(installerPath)).ConfigureAwait(true);
                        RemoveRowsFor(wingetId);
                        var taken = new HashSet<string>(Rows.Select(static r => r.ToPackage().Id), StringComparer.OrdinalIgnoreCase);
                        var package = LibraryPackageFactory.Create(item.App, wingetId, manifest, installerPath, download.SizeBytes, signer, taken, packageFolder);
                        AddRow(new PackageRowViewModel(package));
                        if (done == 0)
                        {
                            item.InstallerIcon = await LibraryIconService.LoadAsync(wingetId, download.InstallerPath, refresh: true).ConfigureAwait(true) ?? item.InstallerIcon;
                        }

                        done++;
                    }
                    catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or TimeoutException or InvalidDataException)
                    {
                        notes.Add($"{wingetId}: {ex.Message}");
                    }
                }

                item.IsDownloaded = done > 0;
                item.IsSelected = false;
                item.Status = done == total
                    ? "Baixado e incluído na fila"
                    : done == 0 ? "Falhou" : $"Baixado {done} de {total}";
                if (notes.Count > 0)
                {
                    failed = true;
                    warnings.AddRange(notes);
                    Status = new StatusMessage($"Problemas em {item.Name}", string.Join(" · ", notes), InfoBarSeverity.Warning);
                }

                ok += done;
                DownloadDone = n + 1;
            }

            Push();
            if (ok > 0)
            {
                _toast.Success("Download concluído", ok == 1 ? "1 pacote baixado e incluído na fila." : $"{ok} pacotes baixados e incluídos na fila.");
            }

            Status = failed
                ? new StatusMessage("Alguns downloads falharam", string.Join(" · ", warnings) + "\nO resto já está na fila.", InfoBarSeverity.Warning)
                : null;
            FooterHint = "Downloads concluídos. Se quiser, adicione instaladores da sua pasta antes de seguir.";
            return !failed;
        }
        finally
        {
            IsBusy = false;
            DownloadProgress = string.Empty;
            OnPropertyChanged(nameof(NextLabel));
            OnPropertyChanged(nameof(NextSymbol));
        }
    }

    /// <summary>
    /// Patch marcado: marca junto o programa que ele modifica (se ainda não está na fila) e desmarca o patch
    /// concorrente (Vencord × Equicord). Se o concorrente já está na fila, o novo não é marcado.
    /// </summary>
    private void ApplyPatchRules(LibraryItemViewModel item)
    {
        if (item.App.Excludes is { } excludes && Library.FirstOrDefault(i => i.App.Id == excludes) is { } other)
        {
            if (other.IsDownloaded)
            {
                item.IsSelected = false;
                Status = new StatusMessage($"{item.Name} não foi marcado",
                    $"{other.Name} já está na fila e modifica o mesmo programa. Remova {other.Name} da fila para trocar.", InfoBarSeverity.Warning);
                return;
            }

            other.IsSelected = false;
        }

        if (item.App.Requires is { } requires && Library.FirstOrDefault(i => i.App.Id == requires) is { } target
            && !target.IsSelected && !target.IsDownloaded && target.CanSelect)
        {
            target.IsSelected = true;
            Status = new StatusMessage($"{target.Name} marcado junto", $"{item.Name} só funciona com o {target.Name} instalado antes.", InfoBarSeverity.Informational);
        }
    }

    private bool CanRun() => !IsBusy;

    [RelayCommand]
    private void MoveUp(PackageRowViewModel? row) => Move(row, -1);

    [RelayCommand]
    private void MoveDown(PackageRowViewModel? row) => Move(row, +1);

    [RelayCommand]
    private void Remove(PackageRowViewModel? row)
    {
        if (row is null)
        {
            return;
        }

        Rows.Remove(row);
        foreach (var item in Library.Where(i => i.Owns(row.WingetId)))
        {
            item.IsDownloaded = Rows.Any(r => item.Owns(r.WingetId));
            item.Status = item.IsDownloaded ? item.Status : string.Empty;
        }

        Renumber();
        Push();
    }

    private void Move(PackageRowViewModel? row, int delta)
    {
        if (row is null)
        {
            return;
        }

        var index = Rows.IndexOf(row);
        var target = index + delta;
        if (index < 0 || target < 0 || target >= Rows.Count)
        {
            return;
        }

        Rows.Move(index, target);
        Renumber();
        Push();
    }

    private async Task ImportAsync()
    {
        if (string.IsNullOrWhiteSpace(InstallerFolder))
        {
            return;
        }

        IsBusy = true;
        Status = new StatusMessage("Lendo a pasta", "Conferindo instaladores e assinaturas digitais. Nada é executado.", InfoBarSeverity.Informational);
        try
        {
            var result = await _importer.ImportAsync(InstallerFolder, CancellationToken.None).ConfigureAwait(true);
            var current = Rows.Select(static r => r.ToPackage()).ToList();
            var merged = PackageFolderImportService.Merge(current, result.Packages);
            ReplaceRows(merged);
            FolderNotes = string.Join(Environment.NewLine, result.Notes);
            Push();
            var count = result.Packages.Count;
            Status = null;
            _toast.Success("Pasta lida",
                count == 1 ? "1 instalador encontrado. Marque o que deve entrar na fila." : $"{count} instaladores encontrados. Marque os que devem entrar na fila.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Status = new StatusMessage("Não foi possível ler a pasta", ex.Message, InfoBarSeverity.Error);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void AddRow(PackageRowViewModel row)
    {
        row.PropertyChanged += OnRowChanged;
        Rows.Add(row);
        Renumber();
    }

    private void RemoveRowsFor(string wingetId)
    {
        foreach (var row in Rows.Where(r => r.WingetId == wingetId).ToList())
        {
            Rows.Remove(row);
        }
    }

    private void ReplaceRows(IEnumerable<InstallerPackage> packages)
    {
        foreach (var row in Rows)
        {
            row.PropertyChanged -= OnRowChanged;
        }

        Rows.Clear();
        foreach (var p in packages)
        {
            AddRow(new PackageRowViewModel(p));
        }
    }

    private void Renumber()
    {
        for (var i = 0; i < Rows.Count; i++)
        {
            Rows[i].Order = i + 1;
        }

        HasRows = Rows.Count > 0;
    }

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!_loading && e.PropertyName is nameof(PackageRowViewModel.Include) or nameof(PackageRowViewModel.Mode) or nameof(PackageRowViewModel.ArgumentsText))
        {
            Push();
        }
    }

    private void Push()
    {
        var settings = new ApplicationsSettings(InstallerFolder, [.. Rows.Select(static r => r.ToPackage())])
        {
            InstallNetFx3 = Library.Any(static i => i.App.WindowsFeature == "NetFx3" && i.IsSelected),
        };
        _session.Update(p => p with { Applications = settings });
        Refresh(settings);
    }

    private void Load()
    {
        _loading = true;
        var settings = _session.Project.Applications;
        InstallerFolder = settings.InstallerFolder;
        ReplaceRows(settings.Packages);
        var downloaded = new HashSet<string>(settings.Packages.Where(static p => p.WingetId is not null).Select(static p => p.WingetId!), StringComparer.OrdinalIgnoreCase);
        foreach (var item in Library)
        {
            if (item.IsWindowsFeature)
            {
                item.IsSelected = item.App.WindowsFeature == "NetFx3" && settings.InstallNetFx3;
                item.Status = item.IsSelected ? LibraryItemViewModel.FeatureIncludedText : string.Empty;
                continue;
            }

            item.IsSelected = false;
            item.IsDownloaded = item.WingetIds.Any(downloaded.Contains);
            item.Status = item.IsDownloaded ? "Baixado" : string.Empty;
        }

        _ = LoadIconsAsync(settings.Packages);

        FolderNotes = string.Empty;
        Status = null;
        _loading = false;
        Refresh(settings);
    }

    /// <summary>Recupera os ícones já extraídos (ou extrai) dos instaladores da biblioteca no projeto.</summary>
    private async Task LoadIconsAsync(IReadOnlyList<InstallerPackage> packages)
    {
        foreach (var item in Library)
        {
            var package = packages.FirstOrDefault(p => item.Owns(p.WingetId));
            item.InstallerIcon = package is null
                ? null
                : await LibraryIconService.LoadAsync(package.WingetId!, package.MainFile, refresh: false).ConfigureAwait(true);
        }
    }

    private void Refresh(ApplicationsSettings settings)
    {
        var queue = settings.Queue.ToList();
        Summary = queue.Count switch
        {
            0 => "Nenhum aplicativo na fila.",
            1 => $"1 aplicativo na fila · {PackageRowViewModel.FormatSize(queue.Sum(static p => p.SizeBytes))}",
            _ => $"{queue.Count} aplicativos na fila · {PackageRowViewModel.FormatSize(queue.Sum(static p => p.SizeBytes))}",
        };

        Issues.Clear();
        foreach (var issue in ApplicationsValidator.Validate(settings))
        {
            Issues.Add(issue);
        }

        HasIssues = Issues.Count > 0;
        RefreshFolderCommand.NotifyCanExecuteChanged();
    }
}
