using System.Xml;
using System.Xml.Linq;

namespace WinForge.Unattend.Xml;

/// <summary>
/// Leitura segura (docs/04, docs/06): DTD proibido, sem resolver externo,
/// limite de tamanho e espaços preservados para round-trip.
/// </summary>
public static class UnattendReader
{
    /// <summary>Limite de caracteres do documento (arquivos reais têm poucos KB).</summary>
    public const long MaxCharacters = 10 * 1024 * 1024;

    public static UnattendDocument Load(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);

        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = MaxCharacters,
            MaxCharactersFromEntities = 0,
            IgnoreWhitespace = false,
            IgnoreComments = false,
            IgnoreProcessingInstructions = false,
            CloseInput = false,
        };

        // Cópia em memória (limitada) para apontar a linha do erro com uma explicação útil.
        using var buffer = new MemoryStream();
        CopyLimited(stream, buffer);
        buffer.Position = 0;

        XDocument xml;
        try
        {
            using var reader = XmlReader.Create(buffer, settings);
            xml = XDocument.Load(reader, LoadOptions.PreserveWhitespace);
        }
        catch (XmlException ex)
        {
            buffer.Position = 0;
            using var text = new StreamReader(buffer, System.Text.Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
            throw new UnattendFormatException(XmlErrorHint.Describe(text.ReadToEnd(), ex), ex);
        }

        if (xml.Root is null || xml.Root.Name != UnattendNames.U("unattend"))
        {
            throw new UnattendFormatException(
                "O arquivo não é um arquivo de resposta do Windows (raiz <unattend> em urn:schemas-microsoft-com:unattend).");
        }

        return new UnattendDocument(xml);
    }

    private static void CopyLimited(Stream source, Stream target)
    {
        // UTF-16 usa até 4 bytes por caractere: acima disso o próprio leitor recusaria.
        var max = MaxCharacters * 4;
        var chunk = new byte[81920];
        long total = 0;
        int read;
        while ((read = source.Read(chunk, 0, chunk.Length)) > 0)
        {
            total += read;
            if (total > max)
            {
                throw new UnattendFormatException("Arquivo grande demais para um arquivo de resposta do Windows.");
            }

            target.Write(chunk, 0, read);
        }
    }

    public static UnattendDocument Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(text));
        return Load(stream);
    }
}
