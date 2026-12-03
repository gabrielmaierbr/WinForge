using CommunityToolkit.Mvvm.ComponentModel;
using WinForge.Core.Images;
using WinForge.Core.Project;
using WinForge.Deployment.Iso;
using WinForge.Unattend.Xml;

namespace WinForge.Studio.Services;

/// <summary>
/// Rascunho atual do Studio. Seleções mudam o rascunho, nunca o Windows (docs/02).
/// O XML importado fica só em memória nesta versão.
/// </summary>
public sealed partial class ProjectSession : ObservableObject
{
    [ObservableProperty]
    private WinForgeProject _project = new();

    [ObservableProperty]
    private string? _filePath;

    [ObservableProperty]
    private bool _isDirty;

    [ObservableProperty]
    private UnattendDocument? _sourceDocument;

    [ObservableProperty]
    private string? _sourceFileName;

    /// <summary>Última inspeção da ISO (memória; refeita ao abrir o projeto).</summary>
    [ObservableProperty]
    private IsoInspectionResult? _inspection;

    /// <summary>Edição escolhida na inspeção atual; filtra idiomas disponíveis.</summary>
    [ObservableProperty]
    private ImageEdition? _selectedEdition;

    /// <summary>Senha da conta do domínio para ingressar na instalação. Só em memória: nunca vai para o projeto.</summary>
    public string DomainJoinPassword { get; set; } = string.Empty;

    /// <summary>Senha do Wi-Fi configurado na instalação. Só em memória: nunca vai para o projeto.</summary>
    public string WifiPassword { get; set; } = string.Empty;

    /// <summary>Chave do Windows informada em ISO de origem. Só em memória: nunca vai para o projeto.</summary>
    public string ProductKey { get; set; } = string.Empty;

    /// <summary>Disparado quando o projeto inteiro é trocado (novo/abrir); as telas recarregam.</summary>
    public event EventHandler? ProjectReplaced;

    public void Update(Func<WinForgeProject, WinForgeProject> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        Project = change(Project);
        IsDirty = true;
    }

    public void Replace(WinForgeProject project, string? filePath)
    {
        ArgumentNullException.ThrowIfNull(project);
        Project = project;
        FilePath = filePath;
        DomainJoinPassword = string.Empty;
        WifiPassword = string.Empty;
        ProductKey = string.Empty;
        SourceDocument = null;
        SourceFileName = null;
        IsDirty = false;
        ProjectReplaced?.Invoke(this, EventArgs.Empty);
    }

    public void MarkSaved(string filePath)
    {
        FilePath = filePath;
        IsDirty = false;
    }

    public void SetSource(UnattendDocument document, string fileName)
    {
        SourceDocument = document;
        SourceFileName = fileName;
        IsDirty = true;
    }
}
