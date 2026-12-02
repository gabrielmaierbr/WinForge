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

        XDocument xml;
        try
        {
            using var reader = XmlReader.Create(stream, settings);
            xml = XDocument.Load(reader, LoadOptions.PreserveWhitespace);
        }
        catch (XmlException ex)
        {
            throw new UnattendFormatException($"XML inválido ou recusado: {ex.Message}", ex);
        }

        if (xml.Root is null || xml.Root.Name != UnattendNames.U("unattend"))
        {
            throw new UnattendFormatException(
                "O arquivo não é um arquivo de resposta do Windows (raiz <unattend> em urn:schemas-microsoft-com:unattend).");
        }

        return new UnattendDocument(xml);
    }

    public static UnattendDocument Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(text));
        return Load(stream);
    }
}
