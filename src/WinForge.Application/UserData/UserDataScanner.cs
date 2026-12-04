using System.Text.Json;
using WinForge.Core.UserData;

namespace WinForge.Application.UserData;

/// <summary>Tamanho de um item antes de copiar.</summary>
public sealed record UserDataSize(long Bytes, int Files);

/// <summary>
/// Procura neste computador o que pode entrar no backup: pastas do usuário, favoritos de cada navegador
/// instalado (cada perfil) e arquivos .pst do Outlook. Só lê.
/// </summary>
public static class UserDataScanner
{
    public static IReadOnlyList<UserDataSource> Find(UserDataPaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var sources = new List<UserDataSource>();
        foreach (var (id, label) in UserDataCatalog.Folders)
        {
            if (paths.Folder(id) is { } folder && Directory.Exists(folder))
            {
                sources.Add(new UserDataSource(id, UserDataKind.Folder, label, folder));
            }
        }

        foreach (var browser in UserDataCatalog.Browsers)
        {
            sources.AddRange(browser.Family == BrowserFamily.Chromium ? FindChromium(browser, paths) : FindFirefox(browser, paths));
        }

        var outlook = Path.Combine(paths.LocalAppData, "Microsoft", "Outlook");
        if (Directory.Exists(outlook) && Directory.EnumerateFiles(outlook, "*.pst").Any())
        {
            sources.Add(new UserDataSource("outlook.pst", UserDataKind.OutlookData, "Arquivos de dados do Outlook (.pst)", outlook));
        }

        return sources;
    }

    /// <summary>Tamanho e número de arquivos do que será copiado.</summary>
    public static UserDataSize Measure(UserDataSource source, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        var files = FilesOf(source, cancellationToken).Files;
        return new UserDataSize(files.Sum(static f => f.Length), files.Count);
    }

    /// <summary>Arquivos copiados para cada tipo de item.</summary>
    internal static (List<UserDataFile> Files, List<string> Skipped) FilesOf(UserDataSource source, CancellationToken cancellationToken)
    {
        switch (source.Kind)
        {
            case UserDataKind.Folder:
                return UserDataFiles.Enumerate(source.SourcePath, cancellationToken);
            case UserDataKind.Printer:
                // Pacote do driver inteiro (o .inf e os arquivos que ele cita); sem pacote, só a configuração.
                return source.SourcePath.Length > 0 && Directory.Exists(source.SourcePath)
                    ? UserDataFiles.Enumerate(source.SourcePath, cancellationToken)
                    : ([], []);
            case UserDataKind.OutlookData:
                return ([.. Directory.EnumerateFiles(source.SourcePath, "*.pst").Select(static f => new UserDataFile(f, Path.GetFileName(f), new FileInfo(f).Length))], []);
            default:
                var names = UserDataCatalog.Browser(source.BrowserId)?.Family == BrowserFamily.Firefox
                    ? FirefoxFiles(source.SourcePath)
                    : [source.SourcePath];
                return ([.. names.Where(File.Exists).Select(f => new UserDataFile(f, RelativeTo(source, f), new FileInfo(f).Length))], []);
        }
    }

    /// <summary>Firefox: o banco de favoritos e ícones e o backup automático mais recente dos favoritos.</summary>
    private static IEnumerable<string> FirefoxFiles(string profile)
    {
        yield return Path.Combine(profile, "places.sqlite");
        yield return Path.Combine(profile, "favicons.sqlite");
        var backups = Path.Combine(profile, "bookmarkbackups");
        if (Directory.Exists(backups))
        {
            var latest = Directory.EnumerateFiles(backups, "*.jsonlz4").OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
            if (latest is not null)
            {
                yield return latest;
            }
        }
    }

    private static string RelativeTo(UserDataSource source, string file) =>
        UserDataCatalog.Browser(source.BrowserId)?.Family == BrowserFamily.Firefox ? Path.GetRelativePath(source.SourcePath, file) : Path.GetFileName(file);

    private static IEnumerable<UserDataSource> FindChromium(BrowserDefinition browser, UserDataPaths paths)
    {
        var root = paths.Expand(browser.Root);
        if (!Directory.Exists(root))
        {
            yield break;
        }

        if (browser.RootIsProfile)
        {
            var file = Path.Combine(root, "Bookmarks");
            if (File.Exists(file))
            {
                yield return new UserDataSource($"bookmarks.{browser.Id}", UserDataKind.Bookmarks, $"Favoritos — {browser.Name}", file, browser.Id);
            }

            yield break;
        }

        var names = ProfileNames(root);
        var profiles = Directory.EnumerateDirectories(root)
            .Select(Path.GetFileName)
            .OfType<string>()
            .Where(name => name == "Default" || name.StartsWith("Profile ", StringComparison.Ordinal))
            .Where(name => File.Exists(Path.Combine(root, name, "Bookmarks")))
            .OrderBy(static name => name == "Default" ? 0 : 1).ThenBy(static name => name, StringComparer.Ordinal)
            .ToList();
        foreach (var profile in profiles)
        {
            var label = profiles.Count == 1
                ? $"Favoritos — {browser.Name}"
                : $"Favoritos — {browser.Name} ({(names.TryGetValue(profile, out var shown) ? shown : profile)})";
            yield return new UserDataSource($"bookmarks.{browser.Id}.{profile}", UserDataKind.Bookmarks, label,
                Path.Combine(root, profile, "Bookmarks"), browser.Id, profile);
        }
    }

    /// <summary>Nome de cada perfil como aparece no navegador (Local State → profile.info_cache).</summary>
    private static Dictionary<string, string> ProfileNames(string root)
    {
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        try
        {
            using var stream = new FileStream(Path.Combine(root, "Local State"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var json = JsonDocument.Parse(stream);
            if (json.RootElement.TryGetProperty("profile", out var profile) && profile.TryGetProperty("info_cache", out var cache))
            {
                foreach (var entry in cache.EnumerateObject())
                {
                    if (entry.Value.TryGetProperty("name", out var name) && name.GetString() is { Length: > 0 } text)
                    {
                        names[entry.Name] = text;
                    }
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // Sem nomes amigáveis: usa o nome da pasta do perfil.
        }

        return names;
    }

    private static IEnumerable<UserDataSource> FindFirefox(BrowserDefinition browser, UserDataPaths paths)
    {
        var profiles = Path.Combine(paths.Expand(browser.Root), "Profiles");
        if (!Directory.Exists(profiles))
        {
            yield break;
        }

        var found = Directory.EnumerateDirectories(profiles)
            .Where(dir => File.Exists(Path.Combine(dir, "places.sqlite")))
            .OrderByDescending(dir => File.GetLastWriteTimeUtc(Path.Combine(dir, "places.sqlite")))
            .ToList();
        foreach (var dir in found)
        {
            var folder = Path.GetFileName(dir);
            var shown = folder.Contains('.', StringComparison.Ordinal) ? folder[(folder.IndexOf('.', StringComparison.Ordinal) + 1)..] : folder;
            var label = found.Count == 1 ? $"Favoritos — {browser.Name}" : $"Favoritos — {browser.Name} ({shown})";
            yield return new UserDataSource($"bookmarks.{browser.Id}.{folder}", UserDataKind.Bookmarks, label, dir, browser.Id, folder);
        }
    }
}
