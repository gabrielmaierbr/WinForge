using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace WinForge.Application.Maintenance;

/// <summary>Arquivo de log candidato: caminho no disco e pasta dentro do zip.</summary>
public sealed record LogSource(string Path, string ZipFolder);

/// <summary>Resumo do pacote: arquivos incluídos e linhas do setuperr.log (erros do Windows Setup).</summary>
public sealed record LogBundleSummary(int Files, long Bytes, int SetupErrorLines, IReadOnlyList<string> Included);

/// <summary>
/// Pacote de diagnóstico da instalação (zip) para descobrir o que falhou: logs do Windows Setup (Panther),
/// DISM, instalação de drivers, scripts do WinForge e a fila do Setup Center.
/// Nunca inclui arquivos de resposta (<c>unattend*.xml</c>, senhas só ocultadas) nem scripts de terceiros;
/// chaves de produto e campos de senha que apareçam nos logs são mascarados.
/// </summary>
public static partial class InstallLogBundle
{
    /// <summary>Arquivos grandes (setupapi, DISM) entram só com o final.</summary>
    public const int MaxBytesPerFile = 8 * 1024 * 1024;

    public static IReadOnlyList<LogSource> Sources(string windowsFolder, string programData, string? deploymentRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(windowsFolder);
        ArgumentException.ThrowIfNullOrWhiteSpace(programData);
        var list = new List<LogSource>
        {
            new(Path.Combine(windowsFolder, "Panther", "setupact.log"), "Panther"),
            new(Path.Combine(windowsFolder, "Panther", "setuperr.log"), "Panther"),
            new(Path.Combine(windowsFolder, "Panther", "UnattendGC", "setupact.log"), @"Panther\UnattendGC"),
            new(Path.Combine(windowsFolder, "Panther", "UnattendGC", "setuperr.log"), @"Panther\UnattendGC"),
            new(Path.Combine(windowsFolder, "Logs", "DISM", "dism.log"), "DISM"),
            new(Path.Combine(windowsFolder, "INF", "setupapi.dev.log"), "Drivers"),
        };

        AddFolder(list, Path.Combine(programData, "WinForge", "Logs"), @"WinForge\Logs");
        if (deploymentRoot is not null)
        {
            AddFolder(list, Path.Combine(deploymentRoot, "Logs"), @"WinForgeDeployment\Logs");
            list.Add(new LogSource(Path.Combine(deploymentRoot, "State", "state.json"), @"WinForgeDeployment\State"));
        }

        return list;
    }

    /// <summary>Quantos candidatos existem e quantas linhas tem o setuperr.log principal (só leitura).</summary>
    public static (int Files, int SetupErrorLines) Peek(IEnumerable<LogSource> sources)
    {
        ArgumentNullException.ThrowIfNull(sources);
        var files = 0;
        var errors = 0;
        foreach (var source in sources)
        {
            if (IsExcluded(source.Path) || !File.Exists(source.Path))
            {
                continue;
            }

            try
            {
                // Conta só o que dá para ler (o pacote pula o resto).
                using (new FileStream(source.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                }

                files++;
                if (string.Equals(Path.GetFileName(source.Path), "setuperr.log", StringComparison.OrdinalIgnoreCase))
                {
                    errors += ReadTail(source.Path).Split('\n').Count(static l => l.Trim().Length > 0);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Sem acesso: fica de fora, como no pacote.
            }
        }

        return (files, errors);
    }

    /// <summary>Nunca entra: arquivos de resposta (com senhas só ocultadas) e qualquer XML.</summary>
    public static bool IsExcluded(string path)
    {
        var name = Path.GetFileName(path);
        return name.Contains("unattend", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Mascara chaves de produto (5×5) e conteúdo de campos de senha.</summary>
    public static string Redact(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        text = ProductKey().Replace(text, "XXXXX-XXXXX-XXXXX-XXXXX-XXXXX");
        return PasswordField().Replace(text, "$1***");
    }

    public static async Task<LogBundleSummary> CreateAsync(string zipPath, IEnumerable<LogSource> sources, string header, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(zipPath);
        ArgumentNullException.ThrowIfNull(sources);
        var included = new List<string>();
        long bytes = 0;
        var errorLines = 0;
        var temp = zipPath + ".tmp";
        await using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
        {
            foreach (var source in sources)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (IsExcluded(source.Path) || !File.Exists(source.Path))
                {
                    continue;
                }

                string text;
                try
                {
                    text = Redact(ReadTail(source.Path));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    continue;
                }

                if (string.Equals(Path.GetFileName(source.Path), "setuperr.log", StringComparison.OrdinalIgnoreCase))
                {
                    errorLines += text.Split('\n').Count(static l => l.Trim().Length > 0);
                }

                var entryName = (source.ZipFolder + "\\" + Path.GetFileName(source.Path)).Replace('\\', '/');
                var entry = zip.CreateEntry(entryName, CompressionLevel.Optimal);
                await using (var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false)))
                {
                    await writer.WriteAsync(text.AsMemory(), cancellationToken).ConfigureAwait(false);
                }

                included.Add(entryName);
                bytes += new FileInfo(source.Path).Length;
            }

            var summary = new StringBuilder(header).AppendLine().AppendLine()
                .AppendLine("Linhas no setuperr.log: " + errorLines.ToString(System.Globalization.CultureInfo.InvariantCulture))
                .AppendLine("Arquivos incluídos:");
            foreach (var name in included)
            {
                summary.AppendLine("- " + name);
            }

            summary.AppendLine().AppendLine("Arquivos de resposta (unattend*.xml) nunca entram; chaves e senhas nos logs aparecem mascaradas.");
            var readme = zip.CreateEntry("resumo.txt", CompressionLevel.Optimal);
            await using (var writer = new StreamWriter(readme.Open(), new UTF8Encoding(true)))
            {
                await writer.WriteAsync(summary.ToString().AsMemory(), cancellationToken).ConfigureAwait(false);
            }
        }

        File.Move(temp, zipPath, overwrite: true);
        return new LogBundleSummary(included.Count, bytes, errorLines, included);
    }

    /// <summary>Lê o arquivo (mesmo aberto pelo Windows) e devolve no máximo o final de <see cref="MaxBytesPerFile"/>.</summary>
    private static string ReadTail(string path)
    {
        using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var start = Math.Max(0, input.Length - MaxBytesPerFile);
        var bom = new byte[2];
        var unicode = input.Read(bom, 0, 2) == 2 && bom[0] == 0xFF && bom[1] == 0xFE;
        input.Position = unicode && start % 2 != 0 ? start + 1 : start;
        using var reader = new StreamReader(input, unicode ? Encoding.Unicode : Encoding.UTF8, detectEncodingFromByteOrderMarks: start == 0);
        var text = reader.ReadToEnd();
        return start > 0 ? $"[... {start / 1024 / 1024} MB iniciais omitidos ...]\n" + text : text;
    }

    private static void AddFolder(List<LogSource> list, string folder, string zipFolder)
    {
        if (!Directory.Exists(folder))
        {
            return;
        }

        foreach (var file in Directory.EnumerateFiles(folder, "*", new EnumerationOptions { RecurseSubdirectories = false, IgnoreInaccessible = true }))
        {
            list.Add(new LogSource(file, zipFolder));
        }
    }

    [GeneratedRegex(@"\b[A-Za-z0-9]{5}(?:-[A-Za-z0-9]{5}){4}\b", RegexOptions.CultureInvariant)]
    private static partial Regex ProductKey();

    [GeneratedRegex(@"(?i)(<(?:Password|Value|PlainText)>|(?:password|senha|pwd)\s*[=:]\s*)[^<\r\n]+", RegexOptions.CultureInvariant)]
    private static partial Regex PasswordField();
}
