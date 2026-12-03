using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinForge.Application.Projects;
using Wpf.Ui.Controls;

namespace WinForge.Studio.ViewModels;

/// <summary>Último card de Gerar ISO: salvar as escolhas num projeto (.winforge.json) para reabrir depois.</summary>
public sealed partial class BuildIsoViewModel
{
    public const string ProjectFilter = "Projeto WinForge (*.winforge.json)|*.winforge.json";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProjectStatus))]
    private StatusMessage? _projectStatus;

    public bool HasProjectStatus => ProjectStatus is not null;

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

    [RelayCommand]
    private Task SaveProjectAsync() => SaveAsync(_session.FilePath);

    [RelayCommand]
    private Task SaveProjectAsAsync() => SaveAsync(null);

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
            ProjectStatus = null;
            _toast.Success("Projeto salvo", "Senhas não são gravadas no arquivo do projeto");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ProjectStatus = new StatusMessage("Não foi possível salvar", ex.Message, InfoBarSeverity.Error);
        }
    }

    private static string SafeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string([.. name.Select(c => invalid.Contains(c) ? '-' : c)]).Trim();
        return cleaned.Length == 0 ? "projeto" : cleaned;
    }
}
