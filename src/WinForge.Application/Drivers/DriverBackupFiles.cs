using System.Security.Cryptography;
using System.Text;
using WinForge.Application.Deployment;
using WinForge.Core.Deployment;
using WinForge.Core.Drivers;

namespace WinForge.Application.Drivers;

/// <summary>Resumo de um backup conferido.</summary>
public sealed record DriverBackupCheck(DriverBackupManifest Manifest, long TotalBytes, IReadOnlyList<string> Problems)
{
    public bool IsValid => Problems.Count == 0;
}

/// <summary>
/// <c>driver-backup.json</c>: monta depois da exportação (SHA-256 de cada arquivo) e confere
/// um backup existente. Um pacote sem <c>.inf</c> ou com arquivo alterado não é considerado válido.
/// </summary>
public static class DriverBackupFiles
{
    public static async Task<DriverBackupManifest> WriteManifestAsync(
        string backupRoot,
        DriverInventory inventory,
        IReadOnlyCollection<string> exported,
        DateTime createdUtc,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(exported);
        var packages = new List<DriverBackupPackage>();
        foreach (var driver in inventory.Drivers.Where(d => exported.Contains(d.PublishedName, StringComparer.OrdinalIgnoreCase)))
        {
            var folder = FolderName(driver.PublishedName);
            var dir = Path.Combine(backupRoot, folder);
            if (!Directory.Exists(dir))
            {
                continue;
            }

            var files = new List<ManifestFile>();
            foreach (var file in Enumerate(dir))
            {
                files.Add(new ManifestFile(Path.GetRelativePath(backupRoot, file.FullName), await HashAsync(file.FullName, cancellationToken).ConfigureAwait(false)));
            }

            packages.Add(new DriverBackupPackage(driver.PublishedName, driver.Provider, driver.ClassName, driver.Version, driver.Date, driver.Devices, folder, files));
        }

        var manifest = new DriverBackupManifest(DriverBackupManifest.CurrentSchemaVersion, createdUtc, inventory.Manufacturer, inventory.Model,
            inventory.WindowsBuild, inventory.Architecture, packages);
        await File.WriteAllTextAsync(Path.Combine(backupRoot, DriverBackupManifest.FileName), DeploymentJson.Serialize(manifest),
            new UTF8Encoding(false), cancellationToken).ConfigureAwait(false);
        return manifest;
    }

    /// <summary>Pasta de cada pacote dentro do backup: o nome publicado sem extensão (ex.: <c>oem12</c>).</summary>
    public static string FolderName(string publishedName) => Path.GetFileNameWithoutExtension(publishedName).ToLowerInvariant();

    /// <summary>Nome sugerido para a pasta do backup: <c>Drivers-&lt;modelo&gt;-AAAAMMDD-HHMM</c>.</summary>
    public static string SuggestFolderName(string model, DateTime now)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var clean = new string([.. model.Select(c => invalid.Contains(c) || c == ' ' ? '-' : c)]).Trim('-');
        if (clean.Length == 0)
        {
            clean = "PC";
        }

        return $"Drivers-{(clean.Length > 40 ? clean[..40] : clean)}-{now:yyyyMMdd-HHmm}";
    }

    /// <summary>
    /// Backups numa pasta: a própria pasta, se for um backup, ou cada subpasta que for (um nível).
    /// Subpastas ilegíveis são ignoradas. Ordem: do mais recente para o mais antigo.
    /// </summary>
    public static async Task<IReadOnlyList<DriverBackupEntry>> FindAsync(string root, CancellationToken cancellationToken)
    {
        if (File.Exists(Path.Combine(root, DriverBackupManifest.FileName)))
        {
            return [new DriverBackupEntry(root, await ReadManifestAsync(root, cancellationToken).ConfigureAwait(false))];
        }

        var list = new List<DriverBackupEntry>();
        if (!Directory.Exists(root))
        {
            return list;
        }

        foreach (var dir in new DirectoryInfo(root).EnumerateDirectories("*", new EnumerationOptions { AttributesToSkip = FileAttributes.ReparsePoint }))
        {
            if (!File.Exists(Path.Combine(dir.FullName, DriverBackupManifest.FileName)))
            {
                continue;
            }

            try
            {
                list.Add(new DriverBackupEntry(dir.FullName, await ReadManifestAsync(dir.FullName, cancellationToken).ConfigureAwait(false)));
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
            {
                System.Diagnostics.Debug.WriteLine(ex.Message);
            }
        }

        return [.. list.OrderByDescending(static e => e.Manifest.CreatedUtc)];
    }

    public static async Task<DriverBackupManifest> ReadManifestAsync(string backupRoot, CancellationToken cancellationToken)
    {
        var path = Path.Combine(backupRoot, DriverBackupManifest.FileName);
        if (!File.Exists(path))
        {
            throw new InvalidDataException($"A pasta não é um backup do WinForge: falta {DriverBackupManifest.FileName}.");
        }

        var manifest = System.Text.Json.JsonSerializer.Deserialize<DriverBackupManifest>(
            await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false), DeploymentJson.Options)
            ?? throw new InvalidDataException($"{DriverBackupManifest.FileName} vazio.");
        return manifest.SchemaVersion == DriverBackupManifest.CurrentSchemaVersion
            ? manifest
            : throw new InvalidDataException($"{DriverBackupManifest.FileName} com versão {manifest.SchemaVersion} não suportada.");
    }

    /// <summary>Confere cada arquivo listado (existe, SHA-256 igual) e se cada pacote tem um <c>.inf</c>.</summary>
    public static async Task<DriverBackupCheck> VerifyAsync(string backupRoot, CancellationToken cancellationToken)
    {
        var manifest = await ReadManifestAsync(backupRoot, cancellationToken).ConfigureAwait(false);
        var problems = new List<string>();
        long total = 0;
        foreach (var package in manifest.Packages)
        {
            problems.AddRange(await VerifyPackageAsync(backupRoot, package, cancellationToken).ConfigureAwait(false));
            total += package.Files.Sum(f => SafeLength(Path.Combine(backupRoot, f.Path)));
        }

        if (manifest.Packages.Count == 0)
        {
            problems.Add("O backup não tem nenhum driver.");
        }

        return new DriverBackupCheck(manifest, total, problems);
    }

    /// <summary>Problemas de um pacote (vazio = íntegro). Caminhos fora do backup são recusados.</summary>
    public static async Task<IReadOnlyList<string>> VerifyPackageAsync(string backupRoot, DriverBackupPackage package, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(package);
        var problems = new List<string>();
        if (!package.Files.Any(static f => f.Path.EndsWith(".inf", StringComparison.OrdinalIgnoreCase)))
        {
            problems.Add($"{package.PublishedName}: nenhum arquivo .inf.");
        }

        foreach (var file in package.Files)
        {
            var full = Inside(backupRoot, file.Path);
            if (full is null)
            {
                problems.Add($"{package.PublishedName}: caminho inválido {file.Path}.");
            }
            else if (!File.Exists(full))
            {
                problems.Add($"{package.PublishedName}: falta {file.Path}.");
            }
            else if (!string.Equals(await HashAsync(full, cancellationToken).ConfigureAwait(false), file.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                problems.Add($"{package.PublishedName}: {file.Path} foi alterado.");
            }
        }

        return problems;
    }

    /// <summary>Caminho completo dentro da raiz, ou nulo se escapar dela.</summary>
    public static string? Inside(string root, string relative)
    {
        var full = Path.GetFullPath(Path.Combine(root, relative));
        var prefix = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? full : null;
    }

    private static IEnumerable<FileInfo> Enumerate(string dir) =>
        new DirectoryInfo(dir).EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint })
            .OrderBy(static f => f.FullName, StringComparer.OrdinalIgnoreCase);

    private static long SafeLength(string path) => File.Exists(path) ? new FileInfo(path).Length : 0;

    private static async Task<string> HashAsync(string path, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16, useAsync: true);
        return Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false));
    }
}
