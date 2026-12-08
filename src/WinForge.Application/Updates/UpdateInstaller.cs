using System.IO.Compression;
using System.Security.Cryptography;

namespace WinForge.Application.Updates;

/// <summary>
/// Atualização do WinForge portátil (zip): baixa o zip do Release, confere o SHA-256 publicado pelo GitHub,
/// renomeia os arquivos atuais para <c>.old</c> (o Windows permite renomear um .exe em execução), coloca os
/// novos no lugar e desfaz tudo se algo falhar. A versão nova apaga os <c>.old</c> ao iniciar.
/// </summary>
public static class UpdateInstaller
{
    public const string OldSuffix = ".old";

    /// <summary>Pasta permite gravar (sem administrador)? Em "Arquivos de Programas" normalmente não.</summary>
    public static bool IsWritable(string folder)
    {
        try
        {
            var probe = Path.Combine(folder, $".wf-write-{Guid.NewGuid():N}.tmp");
            File.WriteAllText(probe, string.Empty);
            File.Delete(probe);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Baixa o zip para <paramref name="targetZip"/> e confere o SHA-256. Apaga o arquivo se não conferir.</summary>
    /// <exception cref="InvalidDataException">SHA-256 diferente do publicado.</exception>
    public static async Task DownloadAsync(HttpClient http, UpdateInfo update, string targetZip, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(update);
        if (update.DownloadUrl is null || update.DownloadSha256 is null)
        {
            throw new InvalidOperationException("O Release não informa o arquivo ou o SHA-256 para conferir.");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(targetZip)!);
        using (var response = await http.GetAsync(new Uri(update.DownloadUrl), HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false))
        {
            response.EnsureSuccessStatusCode();
            var total = response.Content.Headers.ContentLength ?? update.DownloadSize;
            await using var input = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            await using var output = new FileStream(targetZip, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16, useAsync: true);
            var buffer = new byte[1 << 16];
            long read = 0;
            int n;
            while ((n = await input.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
            {
                await output.WriteAsync(buffer.AsMemory(0, n), cancellationToken).ConfigureAwait(false);
                read += n;
                if (total is > 0)
                {
                    progress?.Report(Math.Min(1, (double)read / total.Value));
                }
            }
        }

        if (!await VerifyAsync(targetZip, update.DownloadSha256, cancellationToken).ConfigureAwait(false))
        {
            File.Delete(targetZip);
            throw new InvalidDataException("O arquivo baixado não confere com o SHA-256 publicado. Nada foi alterado.");
        }
    }

    public static async Task<bool> VerifyAsync(string file, string expectedSha256, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16, useAsync: true);
        var hash = Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false));
        return string.Equals(hash, expectedSha256, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Instala o zip em <paramref name="appFolder"/>: cada arquivo atual vira <c>.old</c> e o novo entra no lugar.
    /// Em qualquer falha, desfaz o que já tinha trocado e relança o erro. Devolve os caminhos relativos instalados.
    /// </summary>
    public static IReadOnlyList<string> Install(string zipPath, string appFolder)
    {
        var app = Path.GetFullPath(appFolder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var staging = Path.Combine(Path.GetTempPath(), "WinForge-update-" + Guid.NewGuid().ToString("N"));
        var done = new List<(string Target, bool HadOld)>();
        try
        {
            // ExtractToDirectory recusa entradas que saiam da pasta de destino (zip slip).
            ZipFile.ExtractToDirectory(zipPath, staging);
            var files = Directory.EnumerateFiles(staging, "*", SearchOption.AllDirectories)
                .Select(f => Path.GetRelativePath(staging, f)).ToList();
            if (!files.Any(static f => f.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidDataException("O zip da atualização não contém os executáveis do WinForge.");
            }

            foreach (var relative in files)
            {
                var target = Path.GetFullPath(Path.Combine(app, relative));
                if (!target.StartsWith(app, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException($"Caminho fora da pasta do WinForge recusado: {relative}");
                }

                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                var old = target + OldSuffix;
                var hadOld = File.Exists(target);
                if (hadOld)
                {
                    if (File.Exists(old))
                    {
                        File.Delete(old);
                    }

                    File.Move(target, old);
                }

                done.Add((target, hadOld));
                File.Copy(Path.Combine(staging, relative), target);
            }

            return files;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Rollback(done);
            throw;
        }
        finally
        {
            try
            {
                if (Directory.Exists(staging))
                {
                    Directory.Delete(staging, recursive: true);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Pasta temporária: o Windows limpa depois.
            }
        }
    }

    /// <summary>Pasta dos executáveis auxiliares (Setup Center, Drivers, Oscdimg). Nome neutro para os três idiomas.</summary>
    public const string ToolsFolder = "Tools";

    /// <summary>Nome da pasta até a 1.1.6.</summary>
    public const string LegacyToolsFolder = "Ferramentas";

    private static readonly string[] LegacyToolFiles = ["WinForge SetupCenter.exe", "WinForge Drivers.exe", "oscdimg.exe"];

    /// <summary>Apaga os <c>.old</c> deixados pela atualização anterior (o .exe antigo já não está em uso).</summary>
    public static int CleanupOld(string appFolder)
    {
        var removed = RemoveLegacyToolsFolder(appFolder);
        foreach (var dir in new[] { appFolder, Path.Combine(appFolder, ToolsFolder), Path.Combine(appFolder, LegacyToolsFolder) }.Where(Directory.Exists))
        {
            foreach (var old in Directory.EnumerateFiles(dir, "*" + OldSuffix))
            {
                try
                {
                    File.Delete(old);
                    removed++;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // Ainda em uso (ex.: Setup Center aberto): tenta na próxima abertura.
                }
            }
        }

        return removed;
    }

    /// <summary>
    /// Depois de atualizar para a pasta <c>Tools</c>: apaga as cópias antigas em <c>Ferramentas</c> (só os arquivos do
    /// WinForge) e a pasta, se ficar vazia. Arquivos em uso ficam para a próxima abertura.
    /// </summary>
    public static int RemoveLegacyToolsFolder(string appFolder)
    {
        var legacy = Path.Combine(appFolder, LegacyToolsFolder);
        if (!Directory.Exists(legacy) || !File.Exists(Path.Combine(appFolder, ToolsFolder, LegacyToolFiles[0])))
        {
            return 0;
        }

        var removed = 0;
        foreach (var file in LegacyToolFiles.Select(f => Path.Combine(legacy, f)).Concat(Directory.EnumerateFiles(legacy, "*" + OldSuffix)))
        {
            try
            {
                if (File.Exists(file))
                {
                    File.Delete(file);
                    removed++;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Em uso: tenta na próxima abertura.
            }
        }

        try
        {
            if (!Directory.EnumerateFileSystemEntries(legacy).Any())
            {
                Directory.Delete(legacy);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Fica para depois.
        }

        return removed;
    }

    private static void Rollback(List<(string Target, bool HadOld)> done)
    {
        for (var i = done.Count - 1; i >= 0; i--)
        {
            var (target, hadOld) = done[i];
            try
            {
                if (File.Exists(target))
                {
                    File.Delete(target);
                }

                if (hadOld && File.Exists(target + OldSuffix))
                {
                    File.Move(target + OldSuffix, target);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Continua desfazendo os demais; o .old fica para recuperação manual.
            }
        }
    }
}
