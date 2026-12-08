using System.IO;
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

/// <summary>
/// Início: começar um projeto novo ou abrir um salvo (.winforge.json com as escolhas de todas as etapas).
/// As duas opções levam à etapa 1; salvar fica no fim, em Gerar ISO.
/// </summary>
public sealed partial class HomeViewModel : ObservableObject
{
    private readonly IToastService _toast;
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
    }

    public IReadOnlyList<FlowStep> Steps { get; } =
    [
        new(1, "ISO de origem", "Selecione sua ISO", SymbolRegular.Storage24, typeof(IsoSourcePage)),
        new(2, "Windows e idioma", "Configurações de localização e identidade", SymbolRegular.Globe24, typeof(WindowsPage)),
        new(3, "Usuários", "Criação de usuários", SymbolRegular.People24, typeof(AccountsPage)),
        new(4, "Personalização", "Configure barra de tarefas, papéis de parede, entre outros", SymbolRegular.PaintBrush24, typeof(PersonalizationPage)),
        new(5, "Segurança e sistema", "Configurações avançadas de sistema", SymbolRegular.Shield24, typeof(SecurityPage)),
        new(6, "Debloat seletivo", "Marque o programa que deseja remover durante a instalação", SymbolRegular.Delete24, typeof(DebloatPage)),
        new(7, "Aplicativos", "Escolha programas para serem instalados depois do Windows", SymbolRegular.Apps24, typeof(ApplicationsPage)),
        new(8, "Drivers", "Leve o backup de drivers de um ou mais computadores", SymbolRegular.Wrench24, typeof(DriversPage)),
        new(9, "Dados do usuário", "Salve arquivos, favoritos e impressoras antes de formatar", SymbolRegular.Folder24, typeof(UserDataPage)),
        new(null, "Revisar", "Confira o arquivo de resposta ou exporte só o XML", SymbolRegular.DocumentText24, typeof(ExportPage)),
        new(null, "Gerar ISO", "Gere a nova ISO e salve o projeto", SymbolRegular.ArrowExportLtr24, typeof(BuildIsoPage)),
        new(null, "Pendrive", "Opcional: grave a ISO num pendrive", SymbolRegular.UsbStick24, typeof(UsbPage)),
    ];

    /// <summary>Modelos prontos: começam um projeto novo com as escolhas já marcadas.</summary>
    public IReadOnlyList<PresetCard> Presets { get; } =
    [
        .. ProjectPresets.All.Select(preset => new PresetCard(preset, preset.Id switch
        {
            "privacy" => SymbolRegular.ShieldLock24,
            "gaming" => SymbolRegular.Games24,
            _ => SymbolRegular.Star24,
        })),
    ];

    [RelayCommand]
    private async Task UsePresetAsync(PresetCard? card)
    {
        if (card is null || !ConfirmDiscard())
        {
            return;
        }

        try
        {
            var project = await ProjectPresets.LoadAsync(card.Preset.Id, CancellationToken.None).ConfigureAwait(true);
            _session.Replace(project, null);
            Status = null;
            _toast.Success(card.Preset.Title, "Modelo aplicado. Escolha a ISO e confira cada etapa antes de gerar");
            _navigationService.Navigate(typeof(IsoSourcePage));
        }
        catch (ProjectFileException ex)
        {
            Status = new StatusMessage("Não foi possível usar o modelo", ex.Message, InfoBarSeverity.Error);
        }
    }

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
        Status = null;
        _navigationService.Navigate(typeof(IsoSourcePage));
    }

    [RelayCommand]
    private async Task OpenProjectAsync()
    {
        if (!ConfirmDiscard())
        {
            return;
        }

        var path = _dialogs.OpenFile(BuildIsoViewModel.ProjectFilter, "Abrir projeto WinForge");
        if (path is null)
        {
            return;
        }

        try
        {
            var project = await JsonProjectStore.LoadAsync(path, CancellationToken.None).ConfigureAwait(true);
            _session.Replace(project, path);
            Status = null;
            _toast.Success("Projeto aberto", "Senhas não ficam salvas no projeto: informe-as de novo antes de gerar");
            _navigationService.Navigate(typeof(IsoSourcePage));
        }
        catch (Exception ex) when (ex is ProjectFileException or IOException or UnauthorizedAccessException)
        {
            Status = new StatusMessage("Não foi possível abrir", ex.Message, InfoBarSeverity.Error);
        }
    }

    /// <summary>Projeto novo baseado num autounattend.xml existente (o que o WinForge não gerencia é preservado).</summary>
    [RelayCommand]
    private void ImportXml()
    {
        if (!ConfirmDiscard())
        {
            return;
        }

        var path = _dialogs.OpenFile("Arquivo de resposta (*.xml)|*.xml", "Importar autounattend.xml");
        if (path is null)
        {
            return;
        }

        try
        {
            using var stream = File.OpenRead(path);
            var document = UnattendReader.Load(stream);
            _session.Replace(new WinForgeProject(), null);
            _session.SetSource(document, Path.GetFileName(path));
            Status = null;
            _toast.Success("XML importado", "O conteúdo será preservado. As opções do WinForge começam em Preservar");
            _navigationService.Navigate(typeof(IsoSourcePage));
        }
        catch (Exception ex) when (ex is UnattendFormatException or IOException or UnauthorizedAccessException)
        {
            Status = new StatusMessage("XML recusado", ex.Message, InfoBarSeverity.Error);
        }
    }

    private bool ConfirmDiscard() =>
        !_session.IsDirty || _dialogs.Confirm("Alterações não salvas", "Descartar as alterações do projeto atual?");
}

/// <summary>Cartão de modelo pronto no Início.</summary>
public sealed record PresetCard(ProjectPreset Preset, SymbolRegular Symbol);
