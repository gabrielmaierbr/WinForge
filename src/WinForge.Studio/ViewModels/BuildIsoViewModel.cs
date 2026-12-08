using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinForge.Core.Accounts;
using WinForge.Core.Features;
using WinForge.Core.Personalization;
using WinForge.Core.Validation;
using WinForge.Deployment.Build;
using WinForge.Deployment.Iso;
using WinForge.Studio.Services;
using WinForge.Studio.Views.Pages;
using WinForge.Unattend.Features;
using WinForge.Unattend.Personalization;
using WinForge.Unattend.Xml;
using Wpf.Ui;
using Wpf.Ui.Controls;
using WinForge.Core.Text;

namespace WinForge.Studio.ViewModels;

/// <summary>
/// Tela final: confere tudo, pede confirmação das opções de risco e gera a ISO
/// (autounattend.xml na raiz, payload $OEM$, Setup Center). A ISO original não é alterada.
/// </summary>
public sealed partial class BuildIsoViewModel : ObservableObject, IDisposable
{
    private readonly IToastService _toast;
    private readonly ProjectSession _session;
    private readonly AccountsViewModel _accounts;
    private readonly IsoBuildPipeline _pipeline;
    private readonly IDialogService _dialogs;
    private readonly UsbViewModel _usb;
    private CompileResult? _compiled;
    private CancellationTokenSource? _cts;
    private string? _lastSourceIso;

    /// <summary>"Windows 11 PTBR 26H2.iso" → "Windows 11 PTBR 26H2 WinForge.iso".</summary>
    public static string DefaultOutputName(string sourceIsoPath) =>
        Path.GetFileNameWithoutExtension(sourceIsoPath) + " WinForge.iso";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BuildCommand))]
    private string? _outputFolder;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BuildCommand))]
    private string _outputFileName = "WinForge.iso";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MissingOscdimg), nameof(HasMissingTools))]
    private string? _oscdimgPath;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MissingSetupCenter), nameof(HasMissingTools))]
    private string? _setupCenterPath;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MissingSetupCenter), nameof(HasMissingTools))]
    private bool _needsSetupCenter;

    /// <summary>O card de ferramentas só aparece quando falta alguma (o build.bat já as coloca ao lado do Studio).</summary>
    public bool MissingOscdimg => OscdimgPath is null;

    public bool MissingSetupCenter => NeedsSetupCenter && SetupCenterPath is null;

    public bool HasMissingTools => MissingOscdimg || MissingSetupCenter;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BuildCommand))]
    private bool _hasWeakening;

    /// <summary>Opções que reduzem a proteção, uma por linha (alerta do fim da página).</summary>
    public ObservableCollection<string> WeakeningItems { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BuildCommand))]
    private bool _confirmWeakening;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BuildCommand), nameof(CancelCommand))]
    [NotifyPropertyChangedFor(nameof(IsIdle), nameof(ShowFirstBuild), nameof(ShowFinish), nameof(ShowRebuild))]
    private bool _isBuilding;

    [ObservableProperty]
    private string _stageText = string.Empty;

    [ObservableProperty]
    private double _percent;

    [ObservableProperty]
    private bool _isIndeterminate = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatus))]
    private StatusMessage? _status;

    [ObservableProperty]
    private bool _hasIssues;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BuildCommand))]
    private bool _hasErrors;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowFirstBuild), nameof(ShowFinish), nameof(ShowRebuild))]
    private string? _lastOutput;

    /// <summary>Rodapé antes da primeira ISO: "Gerar ISO".</summary>
    public bool ShowFirstBuild => !IsBuilding && LastOutput is null;

    /// <summary>Rodapé depois de gerar: "Criar pendrive" e "Finalizar".</summary>
    public bool ShowFinish => !IsBuilding && LastOutput is not null;

    /// <summary>Com a ISO pronta, gerar de novo vira botão secundário.</summary>
    public bool ShowRebuild => ShowFinish;

    public BuildIsoViewModel(ProjectSession session, AccountsViewModel accounts, IsoBuildPipeline pipeline, IDialogService dialogs, IToastService toast,
        UsbViewModel usb)
    {
        _toast = toast;
        ArgumentNullException.ThrowIfNull(session);
        _session = session;
        _accounts = accounts;
        _pipeline = pipeline;
        _dialogs = dialogs;
        _usb = usb;
        session.PropertyChanged += (_, _) => OnPropertyChanged(nameof(ProjectName));
    }

    partial void OnIsBuildingChanged(bool value) => _usb.IsIsoBuilding = value;

    partial void OnLastOutputChanged(string? value)
    {
        if (value is not null)
        {
            _usb.OfferGeneratedIso(value);
        }
    }

    /// <summary>Depois da primeira ISO o botão vira "Gerar ISO novamente" (o pendrive é o botão Próximo).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BuildLabel))]
    private bool _hasBuilt;

    public string BuildLabel => HasBuilt ? "Gerar ISO novamente" : "Gerar ISO";

    public ObservableCollection<string> Summary { get; } = [];

    public void Dispose() => _cts?.Dispose();

    public ObservableCollection<ValidationIssue> Issues { get; } = [];

    public bool HasStatus => Status is not null;

    public bool IsIdle => !IsBuilding;

    public void Refresh()
    {
        if (IsBuilding)
        {
            return;
        }

        var project = _session.Project;
        var iso = project.SourceIso;
        if (iso.Path is not null && !string.Equals(iso.Path, _lastSourceIso, StringComparison.OrdinalIgnoreCase))
        {
            // Nome padrão: "<nome da ISO de origem> WinForge.iso"; recalculado quando a origem muda.
            _lastSourceIso = iso.Path;
            OutputFolder ??= Path.GetDirectoryName(iso.Path);
            OutputFileName = DefaultOutputName(iso.Path);
        }

        OscdimgPath ??= OscdimgLocator.Find();
        SetupCenterPath ??= FindSetupCenter();

        var passwordIssues = _accounts.GetPasswordIssues();
        _compiled = FeatureCompiler.CreateDefault().Compile(_session.SourceDocument ?? UnattendDocument.CreateEmpty(), project, _accounts.BuildSecrets());

        var issues = new List<ValidationIssue>(passwordIssues);
        issues.AddRange(_compiled.Report.Issues.Where(i => !(i.Code == "accounts.password.missing" && passwordIssues.Count > 0)));
        if (iso.Path is null || !File.Exists(iso.Path))
        {
            issues.Add(new ValidationIssue("build.noIso", "iso", "Escolha a ISO de origem na etapa 1.", ValidationSeverity.Error));
        }
        else if (project.SourceIso.ImageIndex is null && string.IsNullOrWhiteSpace(_session.ProductKey))
        {
            issues.Add(new ValidationIssue("build.noEdition", "iso", "Escolha a edição do Windows ou coloque seu código de ativação na etapa 1.", ValidationSeverity.Error));
        }

        if (OscdimgPath is null)
        {
            issues.Add(new ValidationIssue("build.noOscdimg", "build", "oscdimg.exe não encontrado. Coloque-o na pasta Tools ao lado do Studio (o build.bat faz isso) ou localize o arquivo.", ValidationSeverity.Error));
        }

        var queue = project.Applications.Queue.ToList();
        foreach (var file in _compiled.MediaFiles.Where(static f => !File.Exists(f.SourcePath)))
        {
            issues.Add(new ValidationIssue("build.missingFile", "personalization", $"Imagem não encontrada: {file.SourcePath}. Escolha de novo em Personalização.", ValidationSeverity.Error));
        }

        foreach (var drivers in project.Drivers.Folders.Where(static d => !File.Exists(Path.Combine(d, WinForge.Core.Drivers.DriverBackupManifest.FileName))))
        {
            issues.Add(new ValidationIssue("build.noDriverBackup", "drivers", $"Backup de drivers não encontrado em {drivers}. Escolha outro em Drivers ou remova.", ValidationSeverity.Error));
        }

        NeedsSetupCenter = project.NeedsSetupCenter;
        if (project.NeedsSetupCenter && SetupCenterPath is null)
        {
            issues.Add(new ValidationIssue("build.noSetupCenter", "build",
                "WinForge SetupCenter.exe não encontrado. Rode o build.bat ou deixe o arquivo na pasta Tools ao lado do Studio.", ValidationSeverity.Error));
        }

        Issues.Clear();
        foreach (var issue in issues.OrderByDescending(static i => i.IsError))
        {
            Issues.Add(issue);
        }

        HasIssues = Issues.Count > 0;
        HasErrors = Issues.Any(static i => i.IsError);

        var weakening = project.Security.WeakeningChoices();
        HasWeakening = weakening.Count > 0;
        WeakeningItems.Clear();
        foreach (var item in weakening)
        {
            WeakeningItems.Add(item);
        }

        if (!HasWeakening)
        {
            ConfirmWeakening = false;
        }

        Summary.Clear();
        Summary.Add($"ISO de origem: {(iso.Path is null ? "não escolhida" : Path.GetFileName(iso.Path))}");
        Summary.Add($"Edição: {iso.EditionName ?? (string.IsNullOrWhiteSpace(_session.ProductKey) ? "não escolhida" : "pelo código de ativação")}");
        Summary.Add($"Nome do computador: {project.ComputerName.Mode switch
        {
            WinForge.Core.Project.ComputerNameMode.Manual => project.ComputerName.Name,
            _ => "aleatório",
        }}");
        Summary.Add($"Idioma e teclado: {(project.Locale.Mode == ChoiceMode.Custom ? $"{project.Locale.UiLanguage} · {string.Join(", ", project.Locale.InputLocales)}" : "não alterar")}");
        Summary.Add($"Contas: {project.Accounts.Mode switch
        {
            AccountCreationMode.Predefined => Plural.Count(project.Accounts.Accounts.Count, "conta predefinida", "contas predefinidas", "nenhuma conta predefinida"),
            AccountCreationMode.OfflineInteractive => "conta local offline",
            _ => "padrão (conta Microsoft na instalação)",
        }}");
        Summary.Add("Personalização: " + Plural.Count(PersonalizationPlanner.Plan(project.Personalization).Count, "ajuste", "ajustes", "nenhum ajuste") + " · Segurança e sistema: " + Plural.Count(SecurityPlanner.Plan(project.EffectiveSecurity()).Edits.Count, "ajuste", "ajustes", "nenhum ajuste"));
        Summary.Add("Debloat: " + Plural.Count(project.Debloat.SelectedIds.Count, "item", "itens", "nenhum item"));
        Summary.Add($"Aplicativos na fila: {queue.Count} ({PackageRowViewModel.FormatSize(queue.Sum(static p => p.SizeBytes))})");
        Summary.Add(project.Drivers.Folders.Count switch { 0 => "Backup de drivers: não incluído", 1 => "Backup de drivers: incluído (restauração opcional no Setup Center)", var n => $"Backups de drivers: {n} computadores (o Setup Center escolhe o deste computador)" });
        Summary.Add(project.DomainJoin.JoinsDuringSetup ? $"Domínio: ingressar em {project.DomainJoin.Domain} na instalação" : "Domínio: configurar depois");
        if (project.Security.PowerPlan != WinForge.Core.Security.PowerPlan.Preserve)
        {
            Summary.Add($"Plano de energia: {WinForge.Core.Security.PowerPlans.Label(project.Security.PowerPlan)}");
        }

        Summary.Add(project.Accounts.StoresPasswordsInMedia || project.DomainJoin.JoinsDuringSetup
            ? "As senhas definidas vão na ISO sem criptografia: guarde-a em local seguro"
            : "Suas informações não são compartilhadas e nem salvas na ISO");
    }

    [RelayCommand]
    private void ChooseOutputFolder()
    {
        var folder = _dialogs.OpenFolder("Pasta onde a nova ISO será salva");
        if (folder is not null)
        {
            OutputFolder = folder;
        }
    }

    [RelayCommand]
    private void LocateOscdimg()
    {
        var file = _dialogs.OpenFile("oscdimg.exe|oscdimg.exe", "Localizar oscdimg.exe (ADK)");
        if (file is not null)
        {
            OscdimgPath = OscdimgLocator.Find(file);
            Refresh();
        }
    }

    [RelayCommand]
    private void LocateSetupCenter()
    {
        var file = _dialogs.OpenFile("WinForge SetupCenter|*.exe", "Localizar WinForge SetupCenter.exe");
        if (file is not null)
        {
            SetupCenterPath = file;
            Refresh();
        }
    }

    [RelayCommand(CanExecute = nameof(CanBuild))]
    private async Task BuildAsync()
    {
        Refresh();
        if (!CanBuild() || _compiled?.Document is null || OutputFolder is null)
        {
            return;
        }

        var name = OutputFileName.EndsWith(".iso", StringComparison.OrdinalIgnoreCase) ? OutputFileName : OutputFileName + ".iso";
        var output = Path.Combine(OutputFolder, name);
        var overwrite = false;
        if (File.Exists(output))
        {
            if (!_dialogs.Confirm("Arquivo existente", $"Já existe \"{name}\". Substituir?"))
            {
                return;
            }

            overwrite = true;
        }

        var request = new IsoBuildRequest(_session.Project.SourceIso.Path!, output, overwrite, _compiled.Document.Xml, _compiled.Assets,
            _session.Project.Applications, SetupCenterPath, OscdimgPath!, _session.Project.Drivers.Folders, _compiled.MediaFiles);

        _cts = new CancellationTokenSource();
        IsBuilding = true;
        Status = null;
        LastOutput = null;
        try
        {
            // Criado aqui, na thread da interface: dentro do Task.Run o Progress avisaria numa thread do pool
            // e a tela (anel da etapa, textos) seria tocada fora da thread dela.
            var progress = new Progress<IsoBuildProgress>(OnProgress);
            var result = await Task.Run(() => _pipeline.BuildAsync(request, progress, _cts.Token)).ConfigureAwait(true);
            LastOutput = result.OutputFile;
            HasBuilt = true;
            Status = null;
            _toast.Success("ISO gerada",
                $"{result.OutputFile} · {result.SizeBytes / 1073741824d:N2} GB · {result.Duration:hh\\:mm\\:ss} · SHA-256 {result.Sha256}");
        }
        catch (OperationCanceledException)
        {
            Status = new StatusMessage("Cancelado", "Nada foi gerado. A pasta de trabalho foi apagada.", InfoBarSeverity.Warning);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or UnauthorizedAccessException or TimeoutException)
        {
            Status = new StatusMessage("Não foi possível gerar a ISO", ex.Message, InfoBarSeverity.Error);
        }
        finally
        {
            IsBuilding = false;
            _cts.Dispose();
            _cts = null;
        }
    }

    private bool CanBuild() =>
        !IsBuilding && !HasErrors && (!HasWeakening || ConfirmWeakening)
        && !string.IsNullOrWhiteSpace(OutputFolder) && !string.IsNullOrWhiteSpace(OutputFileName);

    [RelayCommand(CanExecute = nameof(IsBuilding))]
    private void Cancel() => _cts?.Cancel();

    [RelayCommand]
    private void OpenOutputFolder()
    {
        if (LastOutput is not null)
        {
            Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { "/select,", LastOutput } });
        }
    }

    private void OnProgress(IsoBuildProgress p)
    {
        StageText = p.Message;
        IsIndeterminate = p.Percent is null;
        Percent = p.Percent ?? 0;
    }

    /// <summary>Ao lado do Studio (pasta dist) ou subindo pastas até encontrar dist\WinForge.SetupCenter.exe.</summary>
    private static string? FindSetupCenter()
    {
        // build.bat publica em Tools\WinForge SetupCenter.exe (só é usado depois de formatar);
        // ao lado do Studio e o nome antigo ainda são aceitos.
        string[] names = [@"Tools\WinForge SetupCenter.exe", @"Ferramentas\WinForge SetupCenter.exe", "WinForge SetupCenter.exe", "WinForge.SetupCenter.exe"];
        if (!File.Exists(Path.Combine(AppContext.BaseDirectory, "WinForge.Core.dll")))
        {
            var beside = names.Select(static n => Path.Combine(AppContext.BaseDirectory, n)).FirstOrDefault(File.Exists);
            if (beside is not null)
            {
                return beside;
            }
        }

        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = names.Select(n => Path.Combine(dir.FullName, "dist", n)).FirstOrDefault(File.Exists);
            if (candidate is not null)
            {
                return candidate;
            }
        }

        return null;
    }
}
