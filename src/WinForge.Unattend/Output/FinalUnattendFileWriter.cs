using System.Security.Cryptography;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace WinForge.Unattend.Output;

/// <summary>
/// Grava o <c>autounattend.xml</c> final (ADR-0005): arquivo temporário na mesma pasta,
/// substituição atômica, atributo somente leitura e SHA-256 do conteúdo gravado.
/// Um destino existente só é substituído com <c>overwrite: true</c>.
/// </summary>
public static class FinalUnattendFileWriter
{
    private static readonly XmlWriterSettings Settings = new()
    {
        Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
        Indent = true,
        IndentChars = "  ",
        NewLineChars = "\r\n",
        Async = true,
    };

    public static async Task<FinalUnattendWriteResult> WriteAsync(
        XDocument document,
        string path,
        bool overwrite,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var fullPath = Path.GetFullPath(path);
        var directory = Path.GetDirectoryName(fullPath)
            ?? throw new ArgumentException("Caminho sem diretório.", nameof(path));

        if (File.Exists(fullPath) && !overwrite)
        {
            throw new IOException($"O arquivo já existe e não será sobrescrito sem confirmação: {fullPath}");
        }

        Directory.CreateDirectory(directory);
        var tempPath = Path.Combine(directory, $".{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");

        try
        {
            await using (var stream = new FileStream(
                tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                await using (var writer = XmlWriter.Create(stream, Settings))
                {
                    await document.SaveAsync(writer, cancellationToken).ConfigureAwait(false);
                }

                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            cancellationToken.ThrowIfCancellationRequested();

            if (File.Exists(fullPath))
            {
                File.SetAttributes(fullPath, File.GetAttributes(fullPath) & ~FileAttributes.ReadOnly);
            }

            File.Move(tempPath, fullPath, overwrite: true);
            File.SetAttributes(fullPath, File.GetAttributes(fullPath) | FileAttributes.ReadOnly);

            var bytes = await File.ReadAllBytesAsync(fullPath, cancellationToken).ConfigureAwait(false);
            return new FinalUnattendWriteResult(fullPath, Convert.ToHexString(SHA256.HashData(bytes)), bytes.LongLength);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }
}
