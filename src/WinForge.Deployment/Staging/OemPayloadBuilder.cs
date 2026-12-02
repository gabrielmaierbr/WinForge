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

    public static async Task<PackagesManifest> BuildAsync(
        string stagingRoot,
        ApplicationsSettings applications,
        IReadOnlyList<GeneratedAsset> scripts,
        string? setupCenterExe,
        string? driverBackupFolder,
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

        if (applications.Queue.Any() || driverBackupFolder is not null)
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

        if (driverBackupFolder is not null)
        {
            // Backup de drivers como está: o Setup Center confere os SHA-256 do driver-backup.json antes de restaurar.
            status?.Report("Copiando o backup de drivers…");
            var driversRoot = SafeCombine(root, OemPayload.Drivers);
            foreach (var file in new DirectoryInfo(driverBackupFolder).EnumerateFiles("*",
                         new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint }))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var target = SafeCombine(driversRoot, Path.GetRelativePath(driverBackupFolder, file.FullName));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file.FullName, target, overwrite: true);
                File.SetAttributes(target, FileAttributes.Normal);
            }
        }

        var manifest = PackagesManifestBuilder.Build(applications, deploymentId, p => hashes[p.Id]);
        var manifestPath = SafeCombine(root, OemPayload.PackagesManifest);
        Directory.CreateDirectory(Path.GetDirectoryName(manifestPath)!);
        await File.WriteAllTextAsync(manifestPath, DeploymentJson.Serialize(manifest), new UTF8Encoding(false), cancellationToken).ConfigureAwait(false);
        return manifest;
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
