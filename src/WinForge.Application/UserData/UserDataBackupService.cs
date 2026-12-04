using System.Text.Json;
using System.Text.Json.Serialization;
using WinForge.Core.UserData;

namespace WinForge.Application.UserData;

/// <summary>Progresso da cópia: item atual e bytes copiados do total.</summary>
public sealed record UserDataProgress(string Label, long CopiedBytes, long TotalBytes)
{
    public double Percent => TotalBytes <= 0 ? 0 : Math.Min(100, CopiedBytes * 100.0 / TotalBytes);
}

/// <summary>
/// Backup dos dados do usuário antes de formatar. Copia (nunca move) para uma pasta nova, confere o espaço livre,
/// registra o que não pôde ser copiado e grava <see cref="UserDataManifest.FileName"/> por último:
/// backup sem manifesto é backup incompleto.
/// </summary>
public static class UserDataBackupService
{
    internal static JsonSerializerOptions Json { get; } = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public static async Task<UserDataManifest> BackupAsync(
        IReadOnlyList<UserDataSource> sources,
        string target,
        string computerName,
        string userName,
        DateTime createdUtc,
        IProgress<UserDataProgress>? progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentException.ThrowIfNullOrWhiteSpace(target);
        if (sources.Count == 0)
        {
            throw new ArgumentException("Nada foi escolhido para o backup.", nameof(sources));
        }

        foreach (var folder in sources.Where(static s => s.Kind == UserDataKind.Folder))
        {
            if (UserDataFiles.IsInside(target, folder.SourcePath))
            {
                throw new ArgumentException($"O backup não pode ficar dentro de {folder.Label}. Escolha outra pasta, de preferência um disco externo.", nameof(target));
            }
        }

        if (Directory.Exists(target) && Directory.EnumerateFileSystemEntries(target).Any())
        {
            throw new IOException($"A pasta {target} já existe e não está vazia.");
        }

        // Lista tudo antes: total para o progresso e conferência do espaço livre.
        var plan = sources.Select(source => (Source: source, Listing: UserDataScanner.FilesOf(source, cancellationToken))).ToList();
        var total = plan.Sum(static p => p.Listing.Files.Sum(static f => f.Length));
        var root = Path.GetPathRoot(Path.GetFullPath(target));
        if (root is { Length: > 0 } && new DriveInfo(root) is { IsReady: true } drive && drive.AvailableFreeSpace < total + (64L * 1024 * 1024))
        {
            throw new IOException($"Espaço insuficiente em {root}: o backup precisa de {UserDataCatalog.FormatSize(total)} e há {UserDataCatalog.FormatSize(drive.AvailableFreeSpace)} livres.");
        }

        Directory.CreateDirectory(target);
        var items = new List<UserDataItem>();
        var skippedLines = new List<string>();
        long copied = 0;
        foreach (var (source, listing) in plan)
        {
            var folderName = UserDataCatalog.FolderName(source.Id);
            var itemFolder = Path.Combine(target, folderName);
            Directory.CreateDirectory(itemFolder);
            long bytes = 0;
            var files = 0;
            var skipped = listing.Skipped.Count;
            skippedLines.AddRange(listing.Skipped);
            foreach (var file in listing.Files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    await UserDataFiles.CopyAsync(file.FullPath, Path.Combine(itemFolder, file.RelativePath), cancellationToken).ConfigureAwait(false);
                    bytes += file.Length;
                    files++;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    skipped++;
                    skippedLines.Add($"{file.FullPath} ({ex.Message.Trim()})");
                }

                copied += file.Length;
                progress?.Report(new UserDataProgress(source.Label, copied, total));
            }

            if (source.Kind == UserDataKind.Bookmarks && UserDataCatalog.Browser(source.BrowserId)?.Family == BrowserFamily.Chromium)
            {
                WriteBookmarksHtml(itemFolder, source.Label);
            }

            items.Add(new UserDataItem(source.Id, source.Kind, source.Label, folderName, bytes, files, skipped, source.BrowserId, source.ProfileFolder, source.Printer));
        }

        if (skippedLines.Count > 0)
        {
            await File.WriteAllLinesAsync(Path.Combine(target, UserDataManifest.SkippedFileName), skippedLines, cancellationToken).ConfigureAwait(false);
        }

        var manifest = new UserDataManifest(UserDataManifest.CurrentSchemaVersion, createdUtc, computerName, userName, items);
        await File.WriteAllTextAsync(Path.Combine(target, UserDataManifest.FileName), JsonSerializer.Serialize(manifest, Json), cancellationToken).ConfigureAwait(false);
        return manifest;
    }

    /// <summary>HTML de favoritos ao lado do original: importa em qualquer navegador se a cópia direta não der.</summary>
    private static void WriteBookmarksHtml(string itemFolder, string label)
    {
        var json = Path.Combine(itemFolder, "Bookmarks");
        if (!File.Exists(json))
        {
            return;
        }

        try
        {
            File.WriteAllText(Path.Combine(itemFolder, BookmarksHtmlName), ChromiumBookmarks.ToNetscapeHtml(File.ReadAllText(json), label));
        }
        catch (JsonException)
        {
            // Arquivo de favoritos estranho: o original continua no backup.
        }
    }

    public const string BookmarksHtmlName = "favoritos.html";

    /// <summary>Lê o manifesto de um backup de dados (a pasta escolhida ou uma subpasta direta).</summary>
    public static async Task<(string Folder, UserDataManifest Manifest)?> FindAsync(string folder, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        var candidates = new[] { folder }.Concat(Directory.Exists(folder) ? Directory.EnumerateDirectories(folder).OrderByDescending(Directory.GetLastWriteTimeUtc) : []);
        foreach (var candidate in candidates)
        {
            var path = Path.Combine(candidate, UserDataManifest.FileName);
            if (!File.Exists(path))
            {
                continue;
            }

            var manifest = JsonSerializer.Deserialize<UserDataManifest>(await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false), Json)
                ?? throw new InvalidDataException("Manifesto de dados vazio.");
            if (manifest.SchemaVersion > UserDataManifest.CurrentSchemaVersion)
            {
                throw new InvalidDataException("Backup feito por uma versão mais nova do WinForge. Atualize o programa.");
            }

            return (candidate, manifest);
        }

        return null;
    }
}
