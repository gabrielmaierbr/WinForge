namespace WinForge.Application.Maintenance;

public sealed record TempCleanupResult(long FreedBytes, int Deleted, int Skipped);

/// <summary>
/// Apaga o conteúdo das pastas temporárias (nunca a pasta em si). Arquivos em uso ou sem permissão são pulados;
/// arquivos recentes (menos de <c>minAge</c>) ficam, pois podem ser de um instalador ainda rodando.
/// </summary>
public static class TempCleanup
{
    public static IReadOnlyList<string> DefaultFolders() =>
        [.. new[] { Path.GetTempPath(), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp") }
            .Select(static f => Path.TrimEndingDirectorySeparator(Path.GetFullPath(f)))
            .Distinct(StringComparer.OrdinalIgnoreCase)];

    /// <summary>Pastas aceitas: só as temporárias (evita apagar outra pasta por engano).</summary>
    public static bool IsTempFolder(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        var name = Path.GetFileName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)));
        return name.Equals("Temp", StringComparison.OrdinalIgnoreCase) || name.Equals("Tmp", StringComparison.OrdinalIgnoreCase);
    }

    public static (long Bytes, int Files) Measure(IEnumerable<string> folders, TimeSpan minAge, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(folders);
        long bytes = 0;
        var files = 0;
        foreach (var file in Files(folders, minAge, utcNow))
        {
            bytes += file.Length;
            files++;
        }

        return (bytes, files);
    }

    public static TempCleanupResult Execute(IEnumerable<string> folders, TimeSpan minAge, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(folders);
        var list = folders.Where(IsTempFolder).ToList();
        long freed = 0;
        int deleted = 0, skipped = 0;
        foreach (var file in Files(list, minAge, utcNow).ToList())
        {
            try
            {
                var size = file.Length;
                if ((file.Attributes & FileAttributes.ReadOnly) != 0)
                {
                    file.Attributes &= ~FileAttributes.ReadOnly;
                }

                file.Delete();
                freed += size;
                deleted++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                skipped++;
            }
        }

        foreach (var folder in list.Where(Directory.Exists))
        {
            RemoveEmptyFolders(folder, isRoot: true);
        }

        return new TempCleanupResult(freed, deleted, skipped);
    }

    private static IEnumerable<FileInfo> Files(IEnumerable<string> folders, TimeSpan minAge, DateTime utcNow)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
        foreach (var folder in folders.Where(static f => IsTempFolder(f) && Directory.Exists(f)))
        {
            foreach (var file in new DirectoryInfo(folder).EnumerateFiles("*", options))
            {
                if (utcNow - file.LastWriteTimeUtc >= minAge)
                {
                    yield return file;
                }
            }
        }
    }

    private static void RemoveEmptyFolders(string folder, bool isRoot)
    {
        try
        {
            foreach (var sub in Directory.EnumerateDirectories(folder))
            {
                if ((File.GetAttributes(sub) & FileAttributes.ReparsePoint) == 0)
                {
                    RemoveEmptyFolders(sub, isRoot: false);
                }
            }

            if (!isRoot && !Directory.EnumerateFileSystemEntries(folder).Any())
            {
                Directory.Delete(folder);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Em uso: fica para a próxima.
        }
    }
}
