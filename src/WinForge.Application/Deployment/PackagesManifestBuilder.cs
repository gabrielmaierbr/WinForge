using WinForge.Core.Applications;
using WinForge.Core.Deployment;

namespace WinForge.Application.Deployment;

/// <summary>
/// Monta o <c>packages.json</c> a partir da fila do projeto: só os marcados, na ordem das fases
/// (runtimes → programas da biblioteca → instaladores da pasta do usuário), offline primeiro dentro de cada fase,
/// caminhos relativos em <c>Installers\&lt;id&gt;\</c>. Hashes entram na geração da ISO.
/// </summary>
public static class PackagesManifestBuilder
{
    public static PackagesManifest Build(ApplicationsSettings settings, Guid deploymentId, Func<InstallerPackage, IReadOnlyList<ManifestFile>>? files = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var queue = settings.Queue
            .Select(static (p, index) => (Package: p, Index: index, Stage: StageOf(p)))
            .OrderBy(static x => x.Stage)
            .ThenBy(static x => x.Package.RequiresNetwork)
            .ThenBy(static x => x.Index)
            .ToList();
        var packages = new List<ManifestPackage>();
        for (var i = 0; i < queue.Count; i++)
        {
            var (p, _, stage) = queue[i];
            var relative = p.PackageFolder is null
                ? Path.GetFileName(p.MainFile)
                : Path.GetRelativePath(p.PackageFolder, p.MainFile);
            var relativePath = $@"Installers\{p.Id}\{relative}";
            packages.Add(new ManifestPackage(
                p.Id,
                p.Name,
                p.Kind,
                p.Mode,
                relativePath,
                p.Arguments,
                Order: (i + 1) * 10,
                p.RequiresNetwork,
                files?.Invoke(p) ?? [new ManifestFile(relativePath, null)],
                SuccessExitCodes: [0],
                RebootExitCodes: p.Kind == InstallerKind.Msi ? [3010, 1641] : p.Kind == InstallerKind.Msix ? [3010] : [],
                RunAsUser: p.RunAsUser,
                Stage: stage,
                Prepare: p.Prepare));
        }

        return new PackagesManifest(PackagesManifest.CurrentSchemaVersion, deploymentId, packages);
    }

    /// <summary>Da biblioteca, "Runtimes" vai primeiro e "Patches" por último (depois até da pasta do usuário).</summary>
    public static InstallStage StageOf(InstallerPackage package)
    {
        ArgumentNullException.ThrowIfNull(package);
        if (package.Source == PackageSource.LocalFolder)
        {
            return InstallStage.UserFolder;
        }

        var app = AppLibraryCatalog.All.FirstOrDefault(a =>
            (package.WingetId is not null && a.WingetIds.Contains(package.WingetId, StringComparer.OrdinalIgnoreCase))
            || string.Equals(package.WingetId, DirectInstaller.SourceId(a.Id), StringComparison.OrdinalIgnoreCase));
        return app?.Category switch
        {
            "Runtimes" => InstallStage.Runtime,
            "Patches" => InstallStage.Patch,
            _ => InstallStage.Program,
        };
    }
}
