using WinForge.Core.Validation;
using WinForge.Unattend.Xml;

namespace WinForge.Unattend.Features;

/// <summary>
/// Resultado da compilação. <see cref="Document"/> é nulo quando há erros.
/// <see cref="Assets"/> são arquivos auxiliares que precisam ir para a mídia.
/// </summary>
public sealed record CompileResult(UnattendDocument? Document, ValidationReport Report, IReadOnlyList<GeneratedAsset> Assets, IReadOnlyList<MediaFile>? Files = null)
{
    /// <summary>Arquivos do PC (imagens) que também vão para a mídia.</summary>
    public IReadOnlyList<MediaFile> MediaFiles => Files ?? [];

    public bool RequiresMediaAssets => Assets.Count > 0 || MediaFiles.Count > 0;


    public bool Succeeded => Document is not null && Report.IsValid;
}
