using System.Net.Http;
using System.Security.Cryptography;
using WinForge.Core.Applications;
using WinForge.Windows.Security;

namespace WinForge.Windows.Installers;

/// <summary>
/// Baixa um <see cref="DirectInstaller"/> do fabricante para <c>Library\direct\&lt;id&gt;\</c>, confere o SHA-256 fixo
/// e o editor da assinatura, e extrai o pacote IExpress sem executá-lo. Já baixado e íntegro: não baixa de novo.
/// </summary>
public static class DirectDownloadService
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(30) };

    public static async Task<WingetDownloadResult> DownloadAsync(string libraryId, DirectInstaller source, string cacheRoot,
        IProgress<string>? progress, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(libraryId);
        ArgumentNullException.ThrowIfNull(source);
        var folder = Path.Combine(Path.GetFullPath(cacheRoot), "direct", libraryId);
        var file = Path.Combine(folder, source.FileName);
        var extracted = Path.Combine(folder, "extraido");
        Directory.CreateDirectory(folder);

        if (!File.Exists(file) || !await HashMatchesAsync(file, source.Sha256, cancellationToken).ConfigureAwait(false))
        {
            progress?.Report("Baixando do site do fabricante…");
            var partial = file + ".part";
            using (var response = await Http.GetAsync(new Uri(source.Url), HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                await using var output = File.Create(partial);
                await response.Content.CopyToAsync(output, cancellationToken).ConfigureAwait(false);
            }

            if (!await HashMatchesAsync(partial, source.Sha256, cancellationToken).ConfigureAwait(false))
            {
                File.Delete(partial);
                throw new InvalidOperationException("O arquivo baixado não confere com o SHA-256 esperado e foi descartado.");
            }

            File.Move(partial, file, overwrite: true);
        }

        var signer = AuthenticodeInspector.GetValidSigner(file);
        if (!string.Equals(signer, source.Publisher, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Assinatura inesperada: \"{signer ?? "nenhuma"}\" (esperado {source.Publisher}).");
        }

        progress?.Report("Extraindo…");
        await IExpressExtractor.ExtractAsync(file, extracted, cancellationToken).ConfigureAwait(false);
        var main = Path.Combine(extracted, source.MainFile);
        if (!File.Exists(main))
        {
            throw new InvalidOperationException($"{source.MainFile} não encontrado no pacote extraído.");
        }

        var size = new DirectoryInfo(extracted).EnumerateFiles("*", SearchOption.AllDirectories).Sum(static f => f.Length);
        return new WingetDownloadResult(main, string.Empty, size, extracted);
    }

    private static async Task<bool> HashMatchesAsync(string path, string expected, CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(path);
        var hash = await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
        return Convert.ToHexString(hash).Equals(expected, StringComparison.OrdinalIgnoreCase);
    }
}
