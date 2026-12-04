using System.IO;

namespace WinForge.SetupCenter.Services;

/// <summary>
/// Argumentos: <c>--demo</c>, <c>--manifest &lt;packages.json&gt;</c>, <c>--root &lt;pasta da implantação&gt;</c> e
/// <c>--updates</c> (reaberto pelo RunOnce para continuar o Windows Update depois do reinício).
/// </summary>
public sealed record SetupCenterOptions(bool Demo, string? ManifestPath, string? DeploymentRoot, bool ResumeUpdates = false)
{
    public static SetupCenterOptions Parse(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);
        var demo = args.Any(static a => a.Equals("--demo", StringComparison.OrdinalIgnoreCase));
        return new SetupCenterOptions(demo, Value(args, "--manifest"), Value(args, "--root"),
            args.Any(static a => a.Equals("--updates", StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>
    /// Procura a implantação: argumento, <c>%ProgramData%\WinForge\Deployments\*</c> (mais recente)
    /// ou a cópia <c>%SystemDrive%\WinForgeDeployment</c>.
    /// </summary>
    public (string Manifest, string Root)? Locate()
    {
        if (ManifestPath is not null)
        {
            var manifest = Path.GetFullPath(ManifestPath);
            return (manifest, DeploymentRoot is not null ? Path.GetFullPath(DeploymentRoot) : Path.GetDirectoryName(Path.GetDirectoryName(manifest)!)!);
        }

        var deployments = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "WinForge", "Deployments");
        if (Directory.Exists(deployments))
        {
            var latest = new DirectoryInfo(deployments).GetDirectories()
                .Where(static d => File.Exists(Path.Combine(d.FullName, "Manifests", "packages.json")))
                .OrderByDescending(static d => d.LastWriteTimeUtc).FirstOrDefault();
            if (latest is not null)
            {
                return (Path.Combine(latest.FullName, "Manifests", "packages.json"), latest.FullName);
            }
        }

        var oem = Path.Combine(Path.GetPathRoot(Environment.SystemDirectory) ?? @"C:\", "WinForgeDeployment");
        var oemManifest = Path.Combine(oem, "Manifests", "packages.json");
        return File.Exists(oemManifest) ? (oemManifest, oem) : null;
    }

    private static string? Value(IReadOnlyList<string> args, string name)
    {
        for (var i = 0; i < args.Count - 1; i++)
        {
            if (args[i].Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return args[i + 1];
            }
        }

        return null;
    }
}
