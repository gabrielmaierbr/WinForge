using System.IO;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinForge.Application.Projects;
using WinForge.Core.Project;
using WinForge.Studio.Models;
using WinForge.Studio.Services;
using WinForge.Studio.Views.Pages;
using WinForge.Unattend.Xml;
using Wpf.Ui;
using Wpf.Ui.Controls;

namespace WinForge.Studio.ViewModels;

public sealed partial class HomeViewModel : ObservableObject
{
    private readonly IToastService _toast;
    private const string ProjectFilter = "Projeto WinForge (*.winforge.json)|*.winforge.json";

    private readonly INavigationService _navigationService;
    private readonly ProjectSession _session;
    private readonly IDialogService _dialogs;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatus))]
    private StatusMessage? _status;

    public bool HasStatus => Status is not null;

    public HomeViewModel(INavigationService navigationService, ProjectSession session, IDialogService dialogs, IToastService toast)
    {
        _toast = toast;
        ArgumentNullException.ThrowIfNull(session);
        _navigationService = navigationService;
        _session = session;
        _dialogs = dialogs;
        session.PropertyChanged += OnSessionChanged;
    }

    public IReadOnlyList<FlowStep> Steps { get; } =
    [
        new(1, "ISO de origem", "Selecione sua ISO", "Disponível", SymbolRegular.Storage24, typeof(IsoSourcePage)),
        new(2, "Windows e idioma", "Configurações de localização e identidade", "Disponível", SymbolRegular.Globe24, typeof(WindowsPage)),
        new(3, "Usuários", "Criação de usuários", "Disponível", SymbolRegular.People24, typeof(AccountsPage)),
        new(4, "Personalização", "Configure barra de tarefas, papéis de parede, entre outros", "Disponível", SymbolRegular.PaintBrush24, typeof(PersonalizationPage)),
        new(5, "Segurança e sistema", "Configurações avançadas de sistema", "Disponível", SymbolRegular.Shield24, typeof(SecurityPage)),
        new(6, "Debloat seletivo", "Marque o programa que deseja remover durante a instalação", "Disponível", SymbolRegular.Delete24, typeof(DebloatPage)),
        new(7, "Aplicativos", "Escolha programas para serem instalados depois do Windows", "Disponível", SymbolRegular.Apps24, typeof(ApplicationsPage)),
        new(8, "Revisar e gerar ISO", "Confira o resultado e gere sua nova ISO", "Revisão disponível", SymbolRegular.ArrowExportLtr24, typeof(ExportPage)),
    ];

    public string ProjectName
    {
        get => _session.Project.Name;
        set
        {
            if (value != _session.Project.Name)
            {
                _session.Update(p => p with { Name = value });
            }
        }
    }

    public string ProjectLocation => _session.FilePath ?? "Ainda não salvo";

    public string ProjectState => _session.IsDirty ? "Alterações não salvas" : "Tudo salvo";

    public string SourceLabel => _session.SourceFileName is null
        ? "Sem XML importado"
        : $"XML importado: {_session.SourceFileName}";

    [RelayCommand]
    private void OpenStep(FlowStep? step)
    {
        if (step is not null)
        {
            _navigationService.Navigate(step.PageType);
        }
    }

    [RelayCommand]
    private void NewProject()
    {
        if (!ConfirmDiscard())
        {
            return;
        }

        _session.Replace(new WinForgeProject(), null);
        Status = new StatusMessage("Novo projeto", "Todas as opções começam em Preservar.", InfoBarSeverity.Informational);
    }

    [RelayCommand]
    private async Task OpenProjectAsync()
    {
        if (!ConfirmDiscard())
        {
            return;
        }

        var path = _dialogs.OpenFile(ProjectFilter, "Abrir projeto WinForge");
        if (path is null)
        {
            return;
        }

        try
        {
            var project = await JsonProjectStore.LoadAsync(path, CancellationToken.None).ConfigureAwait(true);
            _session.Replace(project, path);
            Status = null;
            _toast.Success("Projeto aberto", "Senhas não ficam salvas no projeto: informe-as de novo antes de exportar.");
        }
        catch (Exception ex) when (ex is ProjectFileException or IOException or UnauthorizedAccessException)
        {
            Status = new StatusMessage("Não foi possível abrir", ex.Message, InfoBarSeverity.Error);
        }
    }

    [RelayCommand]
    private Task SaveProjectAsync() => SaveAsync(_session.FilePath);

    [RelayCommand]
    private Task SaveProjectAsAsync() => SaveAsync(null);

    [RelayCommand]
    private void ImportXml()
    {
        var path = _dialogs.OpenFile("Arquivo de resposta (*.xml)|*.xml", "Importar autounattend.xml");
        if (path is null)
        {
            return;
        }

        try
        {
            using var stream = File.OpenRead(path);
            var document = UnattendReader.Load(stream);
            _session.SetSource(document, Path.GetFileName(path));
            Status = null;
            _toast.Success("XML importado",
                "O conteúdo será preservado. As opções do WinForge continuam em Preservar até você alterá-las; os valores do arquivo ainda não são lidos para o formulário.");
        }
        catch (Exception ex) when (ex is UnattendFormatException or IOException or UnauthorizedAccessException)
        {
            Status = new StatusMessage("XML recusado", ex.Message, InfoBarSeverity.Error);
        }
    }

    private async Task SaveAsync(string? path)
    {
        path ??= _dialogs.SaveFile(ProjectFilter, "Salvar projeto WinForge", SafeFileName(_session.Project.Name) + JsonProjectStore.FileExtension);
        if (path is null)
        {
            return;
        }

        try
        {
            await JsonProjectStore.SaveAsync(_session.Project, path, CancellationToken.None).ConfigureAwait(true);
            _session.MarkSaved(path);
            Status = null;
            _toast.Success("Projeto salvo", "Senhas não são gravadas no arquivo do projeto.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Status = new StatusMessage("Não foi possível salvar", ex.Message, InfoBarSeverity.Error);
        }
    }

    private bool ConfirmDiscard() =>
        !_session.IsDirty || _dialogs.Confirm("Alterações não salvas", "Descartar as alterações do projeto atual?");

    private static string SafeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string([.. name.Select(c => invalid.Contains(c) ? '-' : c)]).Trim();
        return cleaned.Length == 0 ? "projeto" : cleaned;
    }

    private void OnSessionChanged(object? sender, PropertyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(ProjectName));
        OnPropertyChanged(nameof(ProjectLocation));
        OnPropertyChanged(nameof(ProjectState));
        OnPropertyChanged(nameof(SourceLabel));
    }
}
