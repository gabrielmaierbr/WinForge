using System.Diagnostics;
using WinForge.Core.UserData;

namespace WinForge.Application.UserData;

/// <summary>Resultado de um item restaurado. <see cref="Kind"/>: ok, warn, error (cores na tela).</summary>
public sealed record UserDataRestoreResult(string Id, string Label, string Kind, string Message);

/// <summary>
/// Restaura os itens escolhidos de um backup de dados. Nunca apaga nem sobrescreve: arquivo igual (mesmo tamanho e
/// data) é pulado; diferente fica ao lado com " (backup)" no nome. Favoritos vão direto para o navegador só quando
/// ele está fechado e ainda não tem favoritos; senão ficam como arquivo para importar, na Área de Trabalho.
/// </summary>
public static class UserDataRestoreService
{
    public const string BookmarksDesktopFolder = "Favoritos restaurados";

    public static async Task<IReadOnlyList<UserDataRestoreResult>> RestoreAsync(
        string backupFolder,
        UserDataManifest manifest,
        IReadOnlyCollection<string> selectedIds,
        UserDataPaths paths,
        Func<string, bool> isProcessRunning,
        IProgress<UserDataProgress>? progress,
        CancellationToken cancellationToken,
        IPrinterRestorer? printers = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(backupFolder);
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(selectedIds);
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(isProcessRunning);

        var chosen = manifest.Items.Where(item => selectedIds.Contains(item.Id)).ToList();
        var total = chosen.Sum(static item => item.Bytes);
        long done = 0;
        var results = new List<UserDataRestoreResult>();
        foreach (var item in chosen)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var source = Path.GetFullPath(Path.Combine(backupFolder, item.Folder));
            if (!UserDataFiles.IsInside(source, backupFolder) || !Directory.Exists(source))
            {
                results.Add(new(item.Id, item.Label, "error", "Pasta do item não encontrada no backup"));
                continue;
            }

            try
            {
                var result = item.Kind switch
                {
                    UserDataKind.Folder => await RestoreFolderAsync(item, source, paths.Folder(item.Id), p => progress?.Report(new(item.Label, done + p, total)), cancellationToken).ConfigureAwait(false),
                    UserDataKind.OutlookData => await RestoreFolderAsync(item, source, Path.Combine(paths.LocalAppData, "Microsoft", "Outlook"), p => progress?.Report(new(item.Label, done + p, total)), cancellationToken).ConfigureAwait(false),
                    UserDataKind.Printer => await PrinterRestore.RestoreAsync(item, source, printers, cancellationToken).ConfigureAwait(false),
                    _ => await RestoreBookmarksAsync(item, source, paths, isProcessRunning, cancellationToken).ConfigureAwait(false),
                };
                results.Add(result);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                results.Add(new(item.Id, item.Label, "error", ex.Message));
            }

            done += item.Bytes;
            progress?.Report(new UserDataProgress(item.Label, done, total));
        }

        return results;
    }

    private static async Task<UserDataRestoreResult> RestoreFolderAsync(UserDataItem item, string source, string? target, Action<long> progress, CancellationToken cancellationToken)
    {
        if (target is null)
        {
            return new(item.Id, item.Label, "error", "Pasta de destino não encontrada neste computador");
        }

        var (files, _) = UserDataFiles.Enumerate(source, cancellationToken);
        int restored = 0, same = 0, renamed = 0, failed = 0;
        long bytes = 0;
        foreach (var file in files)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var destination = Path.Combine(target, file.RelativePath);
            try
            {
                if (File.Exists(destination))
                {
                    var existing = new FileInfo(destination);
                    if (existing.Length == file.Length && existing.LastWriteTimeUtc == File.GetLastWriteTimeUtc(file.FullPath))
                    {
                        same++;
                        continue;
                    }

                    destination = UserDataFiles.FreeName(destination);
                    renamed++;
                }

                await UserDataFiles.CopyAsync(file.FullPath, destination, cancellationToken).ConfigureAwait(false);
                restored++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                failed++;
            }
            finally
            {
                bytes += file.Length;
                progress(bytes);
            }
        }

        var parts = new List<string> { $"{restored} arquivos restaurados" };
        if (same > 0)
        {
            parts.Add($"{same} já estavam aqui");
        }

        if (renamed > 0)
        {
            parts.Add($"{renamed} com \"(backup)\" no nome para não substituir");
        }

        if (failed > 0)
        {
            parts.Add($"{failed} com erro");
        }

        if (item.Kind == UserDataKind.OutlookData && restored > 0)
        {
            parts.Add("abra no Outlook em Arquivo › Abrir › Abrir Arquivo de Dados do Outlook");
        }

        return new(item.Id, item.Label, failed > 0 ? "warn" : "ok", string.Join("; ", parts));
    }

    private static async Task<UserDataRestoreResult> RestoreBookmarksAsync(UserDataItem item, string source, UserDataPaths paths, Func<string, bool> isProcessRunning, CancellationToken cancellationToken)
    {
        var browser = UserDataCatalog.Browser(item.BrowserId);
        if (browser is null)
        {
            return new(item.Id, item.Label, "error", "Navegador desconhecido");
        }

        // Cópia para importar à mão, sempre: Área de Trabalho\Favoritos restaurados.
        var desktop = paths.Folder("folder.desktop");
        string? exported = null;
        if (desktop is not null)
        {
            var folder = Path.Combine(desktop, BookmarksDesktopFolder);
            Directory.CreateDirectory(folder);
            var html = Path.Combine(source, UserDataBackupService.BookmarksHtmlName);
            if (File.Exists(html))
            {
                exported = UserDataFiles.FreeNameIfExists(Path.Combine(folder, UserDataCatalog.FolderName(item.Label).Replace('_', ' ') + ".html"));
                await UserDataFiles.CopyAsync(html, exported, cancellationToken).ConfigureAwait(false);
            }
            else if (Directory.Exists(Path.Combine(source, "bookmarkbackups")))
            {
                foreach (var backup in Directory.EnumerateFiles(Path.Combine(source, "bookmarkbackups"), "*.jsonlz4"))
                {
                    exported = UserDataFiles.FreeNameIfExists(Path.Combine(folder, Path.GetFileName(backup)));
                    await UserDataFiles.CopyAsync(backup, exported, cancellationToken).ConfigureAwait(false);
                }
            }
        }

        var fallback = exported is null
            ? string.Empty
            : $"; o arquivo para importar está em Área de Trabalho\\{BookmarksDesktopFolder}";
        if (isProcessRunning(browser.ProcessName))
        {
            return new(item.Id, item.Label, "warn", $"Feche o {browser.Name} e restaure de novo para ir direto ao navegador{fallback}");
        }

        return browser.Family == BrowserFamily.Chromium
            ? await RestoreChromiumAsync(item, source, browser, paths, fallback, cancellationToken).ConfigureAwait(false)
            : await RestoreFirefoxAsync(item, source, browser, paths, fallback, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<UserDataRestoreResult> RestoreChromiumAsync(UserDataItem item, string source, BrowserDefinition browser, UserDataPaths paths, string fallback, CancellationToken cancellationToken)
    {
        var root = paths.Expand(browser.Root);
        var profile = browser.RootIsProfile ? root : Path.Combine(root, item.ProfileFolder ?? "Default");
        if (!Directory.Exists(profile))
        {
            return new(item.Id, item.Label, "warn", $"Abra o {browser.Name} uma vez e restaure de novo para ir direto ao navegador{fallback}");
        }

        var target = Path.Combine(profile, "Bookmarks");
        if (File.Exists(target) && HasBookmarks(target))
        {
            return new(item.Id, item.Label, "warn", $"O {browser.Name} já tem favoritos e eles não foram substituídos{fallback}");
        }

        if (File.Exists(target))
        {
            File.Move(target, UserDataFiles.FreeNameIfExists(target + ".winforge-antigo"));
        }

        File.Delete(Path.Combine(profile, "Bookmarks.bak"));
        await UserDataFiles.CopyAsync(Path.Combine(source, "Bookmarks"), target, cancellationToken).ConfigureAwait(false);
        return new(item.Id, item.Label, "ok", $"Favoritos colocados no {browser.Name}");
    }

    private static bool HasBookmarks(string file)
    {
        try
        {
            return ChromiumBookmarks.Count(File.ReadAllText(file)) > 0;
        }
        catch (System.Text.Json.JsonException)
        {
            return true;
        }
    }

    private static async Task<UserDataRestoreResult> RestoreFirefoxAsync(UserDataItem item, string source, BrowserDefinition browser, UserDataPaths paths, string fallback, CancellationToken cancellationToken)
    {
        var profile = FirefoxDefaultProfile(paths.Expand(browser.Root));
        if (profile is null)
        {
            return new(item.Id, item.Label, "warn", $"Abra o {browser.Name} uma vez e restaure de novo para ir direto ao navegador{fallback}");
        }

        foreach (var name in new[] { "places.sqlite", "favicons.sqlite" })
        {
            var from = Path.Combine(source, name);
            if (!File.Exists(from))
            {
                continue;
            }

            var target = Path.Combine(profile, name);
            if (File.Exists(target))
            {
                File.Move(target, UserDataFiles.FreeNameIfExists(target + ".winforge-antigo"));
            }

            File.Delete(target + "-wal");
            File.Delete(target + "-shm");
            await UserDataFiles.CopyAsync(from, target, cancellationToken).ConfigureAwait(false);
        }

        return new(item.Id, item.Label, "ok", $"Favoritos e histórico colocados no {browser.Name} (o anterior ficou como .winforge-antigo)");
    }

    /// <summary>Perfil padrão do Firefox segundo o profiles.ini (seção Install*, senão o perfil com Default=1).</summary>
    public static string? FirefoxDefaultProfile(string firefoxRoot)
    {
        var ini = Path.Combine(firefoxRoot, "profiles.ini");
        if (!File.Exists(ini))
        {
            return null;
        }

        string? section = null, installDefault = null, profilePath = null, profileDefault = null;
        bool relative = true, isDefault = false;
        void Close()
        {
            if (section is not null && section.StartsWith("Profile", StringComparison.OrdinalIgnoreCase) && profilePath is not null && isDefault)
            {
                profileDefault = relative ? Path.Combine(firefoxRoot, profilePath) : profilePath;
            }
        }

        foreach (var raw in File.ReadAllLines(ini))
        {
            var line = raw.Trim();
            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                Close();
                section = line[1..^1];
                profilePath = null;
                relative = true;
                isDefault = false;
                continue;
            }

            var eq = line.IndexOf('=', StringComparison.Ordinal);
            if (eq <= 0 || section is null)
            {
                continue;
            }

            var (key, value) = (line[..eq], line[(eq + 1)..]);
            if (section.StartsWith("Install", StringComparison.OrdinalIgnoreCase) && key == "Default")
            {
                installDefault ??= value;
            }
            else if (key == "Path")
            {
                profilePath = value.Replace('/', '\\');
            }
            else if (key == "IsRelative")
            {
                relative = value != "0";
            }
            else if (key == "Default")
            {
                isDefault = value == "1";
            }
        }

        Close();
        var chosen = installDefault is not null ? Path.Combine(firefoxRoot, installDefault.Replace('/', '\\')) : profileDefault;
        return chosen is not null && Directory.Exists(chosen) ? chosen : null;
    }

    /// <summary>Processo aberto com este nome (para pedir que o navegador seja fechado).</summary>
    public static bool IsRunning(string processName)
    {
        var processes = Process.GetProcessesByName(processName);
        foreach (var process in processes)
        {
            process.Dispose();
        }

        return processes.Length > 0;
    }
}
