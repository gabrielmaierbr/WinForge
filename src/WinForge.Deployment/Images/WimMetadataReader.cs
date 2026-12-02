using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using WinForge.Core.Images;
using WinForge.Core.Project;

namespace WinForge.Deployment.Images;

/// <summary>
/// Lê a lista de imagens de install.wim/install.esd pelo recurso XML do cabeçalho WIM,
/// sem DISM, sem administrador e sem depender de saída traduzida. Somente leitura.
/// </summary>
public static class WimMetadataReader
{
    public const int HeaderSize = 208;
    private const int XmlResourceOffset = 72;
    private const long MaxXmlBytes = 16 * 1024 * 1024;
    private static readonly byte[] Magic = "MSWIM\0\0\0"u8.ToArray();

    public static async Task<IReadOnlyList<ImageEdition>> ReadAsync(string path, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: true);
        return await ReadAsync(stream, cancellationToken).ConfigureAwait(false);
    }

    public static async Task<IReadOnlyList<ImageEdition>> ReadAsync(Stream stream, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stream);

        var header = new byte[HeaderSize];
        await stream.ReadExactlyAsync(header, cancellationToken).ConfigureAwait(false);
        if (!header.AsSpan(0, Magic.Length).SequenceEqual(Magic))
        {
            throw new WimFormatException("O arquivo não é uma imagem WIM/ESD (assinatura MSWIM ausente).");
        }

        var sizeAndFlags = BinaryPrimitives.ReadUInt64LittleEndian(header.AsSpan(XmlResourceOffset));
        var xmlSize = (long)(sizeAndFlags & 0x00FF_FFFF_FFFF_FFFFUL);
        var xmlOffset = BinaryPrimitives.ReadInt64LittleEndian(header.AsSpan(XmlResourceOffset + 8));

        if (xmlSize <= 2 || xmlSize > MaxXmlBytes || xmlOffset < HeaderSize || xmlOffset + xmlSize > stream.Length)
        {
            throw new WimFormatException("Metadados XML da imagem ausentes ou inválidos.");
        }

        var xmlBytes = new byte[xmlSize];
        stream.Seek(xmlOffset, SeekOrigin.Begin);
        await stream.ReadExactlyAsync(xmlBytes, cancellationToken).ConfigureAwait(false);

        var text = Encoding.Unicode.GetString(xmlBytes).TrimStart('﻿').TrimEnd('\0');
        return Parse(text);
    }

    public static IReadOnlyList<ImageEdition> Parse(string xml)
    {
        XDocument document;
        try
        {
            using var reader = XmlReader.Create(new StringReader(xml), new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersInDocument = MaxXmlBytes,
            });
            document = XDocument.Load(reader);
        }
        catch (XmlException ex)
        {
            throw new WimFormatException("Metadados XML da imagem malformados.", ex);
        }

        return
        [
            .. (document.Root?.Elements("IMAGE") ?? [])
                .Select(ParseImage)
                .OrderBy(static i => i.Index),
        ];
    }

    private static ImageEdition ParseImage(XElement image)
    {
        var windows = image.Element("WINDOWS");
        var version = windows?.Element("VERSION");
        var languages = windows?.Element("LANGUAGES");

        return new ImageEdition(
            Index: Int((string?)image.Attribute("INDEX")) ?? throw new WimFormatException("Imagem sem INDEX."),
            Name: (string?)image.Element("NAME") ?? string.Empty,
            DisplayName: NullIfEmpty((string?)image.Element("DISPLAYNAME")),
            EditionId: NullIfEmpty((string?)windows?.Element("EDITIONID")),
            Architecture: Int((string?)windows?.Element("ARCH")) switch
            {
                9 => TargetArchitecture.Amd64,
                12 => TargetArchitecture.Arm64,
                _ => null,
            },
            Major: Int((string?)version?.Element("MAJOR")),
            Build: Int((string?)version?.Element("BUILD")),
            SpBuild: Int((string?)version?.Element("SPBUILD")),
            Languages: [.. (languages?.Elements("LANGUAGE") ?? []).Select(static l => l.Value.Trim()).Where(static l => l.Length > 0)],
            DefaultLanguage: NullIfEmpty((string?)languages?.Element("DEFAULT")),
            TotalBytes: Long((string?)image.Element("TOTALBYTES")));
    }

    private static int? Int(string? value) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : null;

    private static long? Long(string? value) =>
        long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : null;

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
