using System.Security.Cryptography;
using System.Text;
using WinForge.Application.Deployment;
using WinForge.Core.Applications;
using WinForge.Core.Deployment;
using WinForge.Unattend.Features;

namespace WinForge.Deployment.Staging;

/// <summary>
/// Monta <c>sources\$OEM$\$1\WinForgeDeployment</c> na pasta de trabalho: Setup Center,
/// scripts (UTF-8 com BOM), instaladores (arquivo ou pasta inteira) e <c>packages.json</c>
/// com SHA-256 de todos os arquivos. A pasta original dos instaladores não é alterada.
/// </summary>
public static class OemPayloadBuilder
{
    public static long MeasureInstallers(ApplicationsSettings applications) =>
        applications.Queue.Sum(static p => p.PackageFolder is null ? new FileInfo(p.MainFile).Length : FolderBytes(p.PackageFolder));

    public static long MeasureFolder(string? folder) =>
        folder is not null && Directory.Exists(folder) ? FolderBytes(folder) : 0;

    public static long MeasureFolders(IReadOnlyList<string>? folders) => (folders ?? []).Sum(MeasureFolder);

    /// <summary>Subpasta de cada backup em <c>Drivers\</c>: o nome da pasta original, sem repetir.</summary>
    public static IReadOnlyList<string> DriverTargetNames(IReadOnlyList<string> folders)
    {
        ArgumentNullException.ThrowIfNull(folders);
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var names = new List<string>();
        foreach (var folder in folders)
        {
            var invalid = Path.GetInvalidFileNameChars();
            var name = new string([.. Path.GetFileName(Path.TrimEndingDirectorySeparator(folder)).Select(c => invalid.Contains(c) ? '-' : c)]).Trim(' ', '.');
            if (name.Length == 0)
            {
                name = "Backup";
            }

            var unique = name;
            for (var n = 2; !used.Add(unique); n++)
            {
                unique = $"{name}-{n}";
            }

            names.Add(unique);
        }

        return names;
    }

    public static async Task<PackagesManifest> BuildAsync(
        string stagingRoot,
        ApplicationsSettings applications,
        IReadOnlyList<GeneratedAsset> scripts,
        string? setupCenterExe,
        IReadOnlyList<string>? driverBackupFolders,
        Guid deploymentId,
        IProgress<string>? status,
        CancellationToken cancellationToken,
        IReadOnlyList<MediaFile>? mediaFiles = null)
    {
        ArgumentNullException.ThrowIfNull(applications);
        ArgumentNullException.ThrowIfNull(scripts);
        var root = Path.Combine(stagingRoot, OemPayload.MediaRoot);
        Directory.CreateDirectory(root);

        foreach (var script in scripts)
        {
            var target = SafeCombine(root, script.RelativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            await File.WriteAllTextAsync(target, script.Content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), cancellationToken).ConfigureAwait(false);
        }

        if (applications.Queue.Any() || driverBackupFolders is { Count: > 0 })
        {
            if (setupCenterExe is null || !File.Exists(setupCenterExe))
            {
                throw new FileNotFoundException("WinForge.SetupCenter.exe não encontrado para incluir na ISO.", setupCenterExe);
            }

            var runtime = SafeCombine(root, OemPayload.SetupCenterExe);
            Directory.CreateDirectory(Path.GetDirectoryName(runtime)!);
            File.Copy(setupCenterExe, runtime, overwrite: true);
        }

        var hashes = new Dictionary<string, IReadOnlyList<ManifestFile>>(StringComparer.OrdinalIgnoreCase);
        foreach (var package in applications.Queue)
        {
            cancellationToken.ThrowIfCancellationRequested();
            status?.Report($"Copiando {package.Name}…");
            var packageDir = SafeCombine(root, Path.Combine("Installers", package.Id));
            Directory.CreateDirectory(packageDir);
            var files = new List<ManifestFile>();

            if (package.PackageFolder is null)
            {
                var target = Path.Combine(packageDir, Path.GetFileName(package.MainFile));
                files.Add(await CopyAndHashAsync(package.MainFile, target, root, cancellationToken).ConfigureAwait(false));
            }
            else
            {
                foreach (var file in new DirectoryInfo(package.PackageFolder).EnumerateFiles("*",
                             new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint }))
                {
                    var target = Path.Combine(packageDir, Path.GetRelativePath(package.PackageFolder, file.FullName));
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    files.Add(await CopyAndHashAsync(file.FullName, target, root, cancellationToken).ConfigureAwait(false));
                }
            }

            hashes[package.Id] = files;
        }

        foreach (var file in mediaFiles ?? [])
        {
            // Arquivos do PC do técnico (ex.: papel de parede), copiados como estão.
            var target = SafeCombine(root, file.RelativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file.SourcePath, target, overwrite: true);
            File.SetAttributes(target, FileAttributes.Normal);
        }

        if (driverBackupFolders is { Count: > 0 })
        {
            // Cada backup como está, em Drivers\<pasta>: o Setup Center confere os SHA-256 do driver-backup.json antes de restaurar.
            status?.Report(driverBackupFolders.Count == 1 ? "Copiando o backup de drivers…" : $"Copiando {driverBackupFolders.Count} backups de drivers…");
            var names = DriverTargetNames(driverBackupFolders);
            for (var i = 0; i < driverBackupFolders.Count; i++)
            {
                var source = driverBackupFolders[i];
                var driversRoot = SafeCombine(root, Path.Combine(OemPayload.Drivers, names[i]));
                foreach (var file in new DirectoryInfo(source).EnumerateFiles("*",
                             new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint }))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var target = SafeCombine(driversRoot, Path.GetRelativePath(source, file.FullName));
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    File.Copy(file.FullName, target, overwrite: true);
                    File.SetAttributes(target, FileAttributes.Normal);
                }
            }
        }

        var manifest = PackagesManifestBuilder.Build(applications, deploymentId, p => hashes[p.Id]);
        var manifestPath = SafeCombine(root, OemPayload.PackagesManifest);
        Directory.CreateDirectory(Path.GetDirectoryName(manifestPath)!);
        await File.WriteAllTextAsync(manifestPath, DeploymentJson.Serialize(manifest), new UTF8Encoding(false), cancellationToken).ConfigureAwait(false);
        return manifest;
    }

    /// <summary>
    /// Copia <c>sources\sxs</c> da mídia já preparada para dentro do payload, que o Windows Setup leva ao disco
    /// antes do 1º reinício. Assim o .NET 3.5 instala no specialize mesmo sem o pendrive (ou com Ventoy).
    /// Devolve os bytes copiados; 0 quando a mídia não tem o pacote do NetFx3.
    /// </summary>
    public static long CopyNetFx3Source(string stagingRoot, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stagingRoot);
        var sxs = Path.Combine(stagingRoot, "sources", "sxs");
        if (!Directory.Exists(sxs) || !Directory.EnumerateFiles(sxs, "*netfx3*.cab").Any())
        {
            return 0;
        }

        var target = SafeCombine(Path.Combine(stagingRoot, OemPayload.MediaRoot), OemPayload.NetFx3Source);
        long bytes = 0;
        foreach (var file in new DirectoryInfo(sxs).EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint }))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var destination = Path.Combine(target, Path.GetRelativePath(sxs, file.FullName));
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(file.FullName, destination, overwrite: true);
            File.SetAttributes(destination, FileAttributes.Normal);
            bytes += file.Length;
        }

        return bytes;
    }

    private static async Task<ManifestFile> CopyAndHashAsync(string source, string target, string root, CancellationToken ct)
    {
        using var sha = SHA256.Create();
        await using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, FileOptions.SequentialScan | FileOptions.Asynchronous))
        await using (var output = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20, FileOptions.Asynchronous))
        await using (var crypto = new CryptoStream(output, sha, CryptoStreamMode.Write, leaveOpen: true))
        {
            await input.CopyToAsync(crypto, ct).ConfigureAwait(false);
        }

        File.SetAttributes(target, FileAttributes.Normal);
        return new ManifestFile(Path.GetRelativePath(root, target), Convert.ToHexString(sha.Hash!));
    }

    /// <summary>Recusa caminhos que escapem da raiz do payload.</summary>
    private static string SafeCombine(string root, string relative)
    {
        var full = Path.GetFullPath(Path.Combine(root, relative));
        var prefix = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? full
            : throw new InvalidOperationException($"Caminho fora do payload recusado: {relative}");
    }

    private static long FolderBytes(string folder) =>
        new DirectoryInfo(folder).EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint })
            .Sum(static f => f.Length);
}
