using System.Collections.ObjectModel;
using System.IO;
using System.Security.Cryptography;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinForge.Core.Images;
using WinForge.Core.Project;
using WinForge.Core.Validation;
using WinForge.Deployment.Iso;
using WinForge.Studio.Services;
using Wpf.Ui.Controls;

namespace WinForge.Studio.ViewModels;

/// <summary>
/// Escolha e inspeção da ISO (somente leitura) e da edição de destino.
/// A montagem acontece só quando o usuário clica; a ISO é desmontada ao final.
/// </summary>
public sealed partial class IsoSourceViewModel : ObservableObject
{
    private readonly IToastService _toast;
    private readonly ProjectSession _session;
    private readonly IsoInspector _inspector;
    private readonly IDialogService _dialogs;
    private bool _loading;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasIsoPath))]
    private string? _isoPath;

    /// <summary>"Ler novamente" só faz sentido depois de escolher uma ISO.</summary>
    public bool HasIsoPath => !string.IsNullOrWhiteSpace(IsoPath);

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SelectIsoCommand), nameof(InspectCommand), nameof(ComputeHashCommand))]
    private bool _isBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResult))]
    private IsoInspectionResult? _result;

    [ObservableProperty]
    private ImageEdition? _selectedEdition;

    [ObservableProperty]
    private string? _sha256;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatus))]
    private StatusMessage? _status;

    [ObservableProperty]
    private bool _hasIssues;

    /// <summary>Lendo a ISO (indicador no topo da página).</summary>
    [ObservableProperty]
    private bool _isReading;

    /// <summary>Calculando o SHA-256 (indicador dentro do card da mídia).</summary>
    [ObservableProperty]
    private bool _isHashing;

    public IsoSourceViewModel(ProjectSession session, IsoInspector inspector, IDialogService dialogs, IToastService toast)
    {
        _toast = toast;
        ArgumentNullException.ThrowIfNull(session);
        _session = session;
        _inspector = inspector;
        _dialogs = dialogs;
        session.ProjectReplaced += (_, _) => Load();
        Load();
    }

    public ObservableCollection<ImageEdition> Editions { get; } = [];

    /// <summary>Chave do Windows (opcional). Só em memória: nunca vai para o arquivo do projeto.</summary>
    public string ProductKey
    {
        get => _session.ProductKey;
        set
        {
            _session.ProductKey = value?.Trim() ?? string.Empty;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ProductKeyError));
            OnPropertyChanged(nameof(HasProductKeyError));
        }
    }

    public string? ProductKeyError =>
        ProductKey.Length == 0 || WindowsEditionKeys.NormalizeProductKey(ProductKey) is not null
            ? null
            : "Formato esperado: XXXXX-XXXXX-XXXXX-XXXXX-XXXXX";

    public bool HasProductKeyError => ProductKeyError is not null;

    public ObservableCollection<ValidationIssue> Issues { get; } = [];

    public bool HasResult => Result is not null;

    public bool HasStatus => Status is not null;

    public string Summary => Result is null
        ? string.Empty
        : $"{Path.GetFileName(Result.ImagePath)} · {Result.SizeBytes / 1024d / 1024 / 1024:N2} GB · "
          + $"{Result.Layout.InstallImageKind.ToString().ToUpperInvariant()} · boot "
          + string.Join(" + ", new[] { Result.Layout.SupportsUefi ? "UEFI" : null, Result.Layout.SupportsBios ? "BIOS" : null }.Where(static s => s is not null))
          + $" · idiomas: {string.Join(", ", Result.AllLanguages)}";

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task SelectIsoAsync()
    {
        var path = _dialogs.OpenFile("Imagem de disco (*.iso)|*.iso", "Escolher a ISO oficial do Windows");
        if (path is null)
        {
            return;
        }

        IsoPath = path;
        Sha256 = null;
        await InspectAsync().ConfigureAwait(true);
    }

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task InspectAsync()
    {
        if (string.IsNullOrWhiteSpace(IsoPath))
        {
            return;
        }

        IsBusy = true;
        IsReading = true;
        Status = null;
        try
        {
            var result = await _inspector.InspectAsync(IsoPath, CancellationToken.None).ConfigureAwait(true);
            Apply(result);
            if (result.Layout.IsUsable)
            {
                Status = null;
                _toast.Success("ISO lida", result.Editions.Count == 1 ? "1 edição encontrada." : $"{result.Editions.Count} edições encontradas.");
            }
            else
            {
                Status = new StatusMessage("ISO com problemas", "Veja os itens abaixo. Ela não pode ser usada assim.", InfoBarSeverity.Error);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or TimeoutException or InvalidOperationException)
        {
            Status = new StatusMessage("Não foi possível ler a ISO", ex.Message, InfoBarSeverity.Error);
        }
        finally
        {
            IsBusy = false;
            IsReading = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task ComputeHashAsync()
    {
        if (string.IsNullOrWhiteSpace(IsoPath) || !File.Exists(IsoPath))
        {
            return;
        }

        IsBusy = true;
        IsHashing = true;
        try
        {
            await using var stream = new FileStream(IsoPath, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, useAsync: true);
            Sha256 = Convert.ToHexString(await SHA256.HashDataAsync(stream).ConfigureAwait(true));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Status = new StatusMessage("Não foi possível calcular o hash", ex.Message, InfoBarSeverity.Error);
        }
        finally
        {
            IsBusy = false;
            IsHashing = false;
        }
    }

    private bool CanRun() => !IsBusy;

    partial void OnSelectedEditionChanged(ImageEdition? value)
    {
        if (_loading || value is null || Result is null)
        {
            return;
        }

        var architecture = value.Architecture ?? TargetArchitecture.Amd64;
        _session.Update(p => p with
        {
            Target = new WindowsTarget(architecture, value.Build, value.EditionId),
            SourceIso = new SourceIsoSettings(Result.ImagePath, value.Index, value.Label),
        });
        _session.SelectedEdition = value;
    }

    private void Apply(IsoInspectionResult result)
    {
        _loading = true;
        Result = result;
        _session.Inspection = result;
        Editions.Clear();
        foreach (var edition in result.Editions)
        {
            Editions.Add(edition);
        }

        Issues.Clear();
        foreach (var issue in result.Layout.Issues)
        {
            Issues.Add(issue);
        }

        HasIssues = Issues.Count > 0;
        OnPropertyChanged(nameof(Summary));
        _loading = false;

        var savedIndex = _session.Project.SourceIso.ImageIndex;
        SelectedEdition = Editions.FirstOrDefault(e => e.Index == savedIndex)
            ?? Editions.FirstOrDefault(static e => e.EditionId == "Professional")
            ?? Editions.FirstOrDefault();
    }

    private void Load()
    {
        _loading = true;
        IsoPath = _session.Project.SourceIso.Path;
        Result = null;
        Sha256 = null;
        Editions.Clear();
        Issues.Clear();
        HasIssues = false;
        SelectedEdition = null;
        _session.Inspection = null;
        _session.SelectedEdition = null;
        OnPropertyChanged(nameof(ProductKey));
        OnPropertyChanged(nameof(ProductKeyError));
        OnPropertyChanged(nameof(HasProductKeyError));
        Status = IsoPath is null
            ? null
            : new StatusMessage("ISO do projeto", "Clique em \"Ler novamente\" para conferir a ISO e as edições.", InfoBarSeverity.Informational);
        OnPropertyChanged(nameof(Summary));
        _loading = false;
    }
}
