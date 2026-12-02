using WinForge.Core.Project;
using WinForge.Core.Validation;
using WinForge.Unattend.Security;
using WinForge.Unattend.Xml;

namespace WinForge.Unattend.Features;

/// <summary>Estado de uma compilação: documento de trabalho, projeto congelado e problemas.</summary>
public sealed class FeatureCompilationContext
{
    private readonly List<ValidationIssue> _issues = [];
    private readonly List<GeneratedAsset> _assets = [];
    private readonly List<MediaFile> _files = [];

    public FeatureCompilationContext(UnattendDocument document, WinForgeProject project, UnattendSecrets secrets)
    {
        Document = document;
        Project = project;
        Secrets = secrets;
    }

    public UnattendDocument Document { get; }

    public WinForgeProject Project { get; }

    public UnattendSecrets Secrets { get; }

    public string Architecture => Project.Target.ProcessorArchitecture;

    public IReadOnlyList<ValidationIssue> Issues => _issues;

    public IReadOnlyList<GeneratedAsset> Assets => _assets;

    public IReadOnlyList<MediaFile> Files => _files;

    public void Report(ValidationIssue issue) => _issues.Add(issue);

    /// <summary>Registra um arquivo do PC para copiar para a mídia; substitui um já registrado no mesmo caminho.</summary>
    public void AddFile(MediaFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        _files.RemoveAll(f => string.Equals(f.RelativePath, file.RelativePath, StringComparison.OrdinalIgnoreCase));
        _files.Add(file);
    }

    /// <summary>Registra arquivo auxiliar; substitui um já registrado no mesmo caminho.</summary>
    public void AddAsset(GeneratedAsset asset)
    {
        ArgumentNullException.ThrowIfNull(asset);
        _assets.RemoveAll(a => string.Equals(a.RelativePath, asset.RelativePath, StringComparison.OrdinalIgnoreCase));
        _assets.Add(asset);
    }
}
