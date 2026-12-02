using WinForge.Core.Deployment;

namespace WinForge.Application.Deployment;

public sealed record CleanupItem(string PackageId, string Name, string Folder, long Bytes);

/// <summary>
/// Limpeza opcional (docs/05): apaga só <c>Installers\&lt;id&gt;</c> de aplicativos instalados com sucesso.
/// Falhas, interrompidos, pendentes e ignorados ficam (evidência e nova tentativa); logs, estado,
/// relatórios, drivers e papéis de parede nunca são tocados.
/// </summary>
public static class InstallerCleanup
{
    public static IReadOnlyList<CleanupItem> Plan(PackagesManifest manifest, DeploymentState state, string deploymentRoot)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(state);
        var installers = Path.GetFullPath(Path.Combine(deploymentRoot, "Installers"));
        var items = new List<CleanupItem>();
        foreach (var package in manifest.Packages)
        {
            var run = state.Packages.FirstOrDefault(r => r.Id == package.Id);
            if (run?.Status is not (PackageStatus.Succeeded or PackageStatus.RebootPending))
            {
                continue;
            }

            var folder = Path.GetFullPath(Path.Combine(installers, package.Id));
            if (!folder.StartsWith(installers + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || !Directory.Exists(folder))
            {
                continue;
            }

            var bytes = new DirectoryInfo(folder).EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint })
                .Sum(static f => f.Length);
            items.Add(new CleanupItem(package.Id, package.Name, folder, bytes));
        }

        return items;
    }

    /// <summary>Apaga as pastas planejadas. Retorna os bytes liberados e os nomes que não puderam ser apagados.</summary>
    public static (long Freed, IReadOnlyList<string> Failed) Execute(IReadOnlyList<CleanupItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        long freed = 0;
        var failed = new List<string>();
        foreach (var item in items)
        {
            try
            {
                foreach (var file in new DirectoryInfo(item.Folder).EnumerateFiles("*", SearchOption.AllDirectories))
                {
                    file.Attributes = FileAttributes.Normal;
                }

                Directory.Delete(item.Folder, recursive: true);
                freed += item.Bytes;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                failed.Add(item.Name);
            }
        }

        return (freed, failed);
    }
}
