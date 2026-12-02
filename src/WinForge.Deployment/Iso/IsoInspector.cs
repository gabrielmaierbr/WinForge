using WinForge.Core.Contracts;
using WinForge.Core.Images;
using WinForge.Core.Validation;
using WinForge.Deployment.Images;

namespace WinForge.Deployment.Iso;

/// <summary>
/// Monta a ISO somente leitura, confere a estrutura, lê as edições e desmonta
/// (apenas se a montagem foi nossa). A ISO original nunca é alterada.
/// </summary>
public sealed class IsoInspector(IIsoMounter mounter)
{
    public async Task<IsoInspectionResult> InspectAsync(string isoPath, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(isoPath);
        var file = new FileInfo(Path.GetFullPath(isoPath));
        if (!file.Exists)
        {
            throw new FileNotFoundException("ISO não encontrada.", file.FullName);
        }

        var mounted = await mounter.MountReadOnlyAsync(file.FullName, cancellationToken).ConfigureAwait(false);
        try
        {
            var layout = MediaLayoutInspector.Inspect(mounted.RootPath);
            IReadOnlyList<ImageEdition> editions = [];

            if (layout.InstallImagePath is not null && layout.InstallImageKind is InstallImageKind.Wim or InstallImageKind.Esd)
            {
                try
                {
                    editions = await WimMetadataReader.ReadAsync(layout.InstallImagePath, cancellationToken).ConfigureAwait(false);
                }
                catch (WimFormatException ex)
                {
                    layout = layout with
                    {
                        Issues = [.. layout.Issues, new ValidationIssue("media.metadataUnreadable", "iso", ex.Message, ValidationSeverity.Error)],
                    };
                }
            }

            if (editions.Count > 0 && !editions.Any(static e => e.IsWindows11))
            {
                layout = layout with
                {
                    Issues = [.. layout.Issues, new ValidationIssue("media.notWindows11", "iso",
                        "Nenhuma edição de Windows 11 encontrada. O alvo inicial do WinForge é Windows 11 x64.", ValidationSeverity.Warning)],
                };
            }

            return new IsoInspectionResult(file.FullName, file.Length, file.LastWriteTimeUtc, layout, editions);
        }
        finally
        {
            await mounter.DismountAsync(mounted, CancellationToken.None).ConfigureAwait(false);
        }
    }
}
