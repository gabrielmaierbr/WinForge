using System.Text;
using WinForge.Core.Applications;
using WinForge.Windows.Processes;

namespace WinForge.Windows.Installers;

/// <summary>
/// Baixa o instalador oficial com <c>winget download</c> (ADR-0008) para uma pasta de cache
/// própria do WinForge. O winget confere o SHA-256 do manifesto. Nada é instalado.
/// </summary>
public static class WingetDownloadService
{
    public static string DefaultCacheRoot =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinForge", "Library");

    public static async Task<bool> IsAvailableAsync(CancellationToken cancellationToken)
    {
        try
        {
            var r = await ProcessRunner.RunAsync("winget.exe", ["--version"], null, TimeSpan.FromSeconds(30), cancellationToken).ConfigureAwait(false);
            return r.ExitCode == 0;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    public static async Task<WingetDownloadResult> DownloadAsync(string wingetId, string cacheRoot, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(wingetId);
        ArgumentException.ThrowIfNullOrWhiteSpace(cacheRoot);
        var folder = Path.Combine(Path.GetFullPath(cacheRoot), Sanitize(wingetId));

        // Pasta de cache exclusiva do WinForge para este pacote: recriada a cada download.
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }

        Directory.CreateDirectory(folder);

        var result = await RunAsync(wingetId, folder, withScope: true, cancellationToken).ConfigureAwait(false);
        if (result.ExitCode != 0)
        {
            // Alguns pacotes não declaram escopo de máquina.
            result = await RunAsync(wingetId, folder, withScope: false, cancellationToken).ConfigureAwait(false);
        }

        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException($"winget não conseguiu baixar {wingetId} (código {result.ExitCode}). {LastLine(result.StandardOutput)}");
        }

        var files = new DirectoryInfo(folder).GetFiles("*", SearchOption.AllDirectories);
        var manifest = files.FirstOrDefault(static f => f.Extension.Equals(".yaml", StringComparison.OrdinalIgnoreCase));
        // Instalador principal fica na raiz; dependências (MSIX) o winget põe em subpastas.
        var candidates = files.Where(static f => !f.Extension.Equals(".yaml", StringComparison.OrdinalIgnoreCase)).ToList();
        var installer = candidates.Where(f => string.Equals(f.DirectoryName, folder, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(static f => f.Length).FirstOrDefault()
            ?? candidates.OrderByDescending(static f => f.Length).FirstOrDefault();
        if (installer is null)
        {
            throw new InvalidOperationException($"O winget terminou, mas nenhum instalador de {wingetId} foi encontrado.");
        }

        var manifestText = manifest is null ? string.Empty : await File.ReadAllTextAsync(manifest.FullName, Encoding.UTF8, cancellationToken).ConfigureAwait(false);
        var hasDependencies = InstallerFiles.IsMsix(installer.FullName)
            && candidates.Any(f => f != installer && InstallerFiles.IsMsix(f.FullName));
        return new WingetDownloadResult(installer.FullName, manifestText, installer.Length, hasDependencies ? folder : null);
    }

    private static Task<ProcessResult> RunAsync(string id, string folder, bool withScope, CancellationToken ct)
    {
        List<string> args =
        [
            "download", "--id", id, "--exact", "--source", "winget", "--architecture", "x64",
            "--download-directory", folder,
            "--accept-package-agreements", "--accept-source-agreements", "--disable-interactivity",
        ];
        if (withScope)
        {
            args.InsertRange(args.Count - 3, ["--scope", "machine"]);
        }

        return ProcessRunner.RunAsync("winget.exe", args, null, TimeSpan.FromMinutes(30), ct);
    }

    private static string Sanitize(string id) =>
        string.Concat(id.Select(static c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_' ? c : '_'));

    private static string LastLine(string text) =>
        text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault() ?? string.Empty;
}
