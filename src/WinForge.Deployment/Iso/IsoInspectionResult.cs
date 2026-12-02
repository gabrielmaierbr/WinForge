using WinForge.Core.Images;

namespace WinForge.Deployment.Iso;

/// <summary>Resultado da inspeção de uma ISO (somente leitura).</summary>
public sealed record IsoInspectionResult(
    string ImagePath,
    long SizeBytes,
    DateTime LastWriteUtc,
    MediaLayout Layout,
    IReadOnlyList<ImageEdition> Editions)
{
    public IReadOnlyList<string> AllLanguages =>
        [.. Editions.SelectMany(static e => e.Languages).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase)];
}
