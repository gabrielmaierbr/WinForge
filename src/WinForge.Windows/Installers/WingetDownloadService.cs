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

        // Do mais específico ao mais aberto: x64 + máquina, x64 em qualquer escopo, e sem arquitetura
        // (pacotes só x86, como os Visual C++ x86, Steam e WinSCP). Só tenta o próximo quando o winget
        // diz que nenhum instalador (ou dependência) combina com o filtro; outros erros (rede, hash) param na hora.
        ProcessResult? result = null;
        foreach (var (architecture, scope) in Attempts)
        {
            result = await RunAsync(wingetId, folder, architecture, scope, cancellationToken).ConfigureAwait(false);
            if (!IsFilterMismatch(result.ExitCode))
            {
                break;
            }
        }

        if (result!.ExitCode != 0)
        {
            throw new InvalidOperationException(IsFilterMismatch(result.ExitCode)
                ? $"winget não encontrou instalador compatível com este Windows para {wingetId}."
                : $"winget não conseguiu baixar {wingetId} (código 0x{result.ExitCode:X8}). {LastLine(result.StandardOutput)}");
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

    /// <summary>APPINSTALLER_CLI_ERROR_NO_APPLICABLE_INSTALLER (0x8A150010): nenhum instalador combina com os filtros.</summary>
    public const int NoApplicableInstaller = unchecked((int)0x8A150010);

    /// <summary>
    /// APPINSTALLER_CLI_ERROR_INSTALL_DEPENDENCIES (0x8A150104): uma dependência não tem instalador com o filtro
    /// (ex.: Equilotl depende do Discord, que só existe por usuário; com <c>--scope machine</c> falha).
    /// </summary>
    public const int DependenciesFailed = unchecked((int)0x8A150104);

    /// <summary>Erros em que um filtro mais aberto pode resolver: segue para a próxima tentativa.</summary>
    public static bool IsFilterMismatch(int exitCode) => exitCode is NoApplicableInstaller or DependenciesFailed;

    /// <summary>Ordem das tentativas (arquitetura, escopo); <c>null</c> = sem filtro.</summary>
    public static IReadOnlyList<(string? Architecture, string? Scope)> Attempts { get; } =
        [("x64", "machine"), ("x64", null), (null, "machine"), (null, null)];

    /// <summary>Argumentos do <c>winget download</c> de uma tentativa (fixos, via ArgumentList).</summary>
    public static IReadOnlyList<string> BuildArguments(string id, string folder, string? architecture, string? scope)
    {
        List<string> args = ["download", "--id", id, "--exact", "--source", "winget"];
        if (architecture is not null)
        {
            args.AddRange(["--architecture", architecture]);
        }

        if (scope is not null)
        {
            args.AddRange(["--scope", scope]);
        }

        args.AddRange(["--download-directory", folder, "--accept-package-agreements", "--accept-source-agreements", "--disable-interactivity"]);
        return args;
    }

    private static Task<ProcessResult> RunAsync(string id, string folder, string? architecture, string? scope, CancellationToken ct) =>
        ProcessRunner.RunAsync("winget.exe", BuildArguments(id, folder, architecture, scope), null, TimeSpan.FromMinutes(30), ct);

    private static string Sanitize(string id) =>
        string.Concat(id.Select(static c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_' ? c : '_'));

    private static string LastLine(string text) =>
        text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault() ?? string.Empty;
}
