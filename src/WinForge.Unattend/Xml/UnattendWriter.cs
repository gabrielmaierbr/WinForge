using System.Text;
using System.Xml;

namespace WinForge.Unattend.Xml;

/// <summary>Serialização para prévia e testes. O arquivo final usa <c>FinalUnattendFileWriter</c>.</summary>
public static class UnattendWriter
{
    public static XmlWriterSettings CreateSettings() => new()
    {
        Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
        Indent = true,
        IndentChars = "  ",
        NewLineChars = "\r\n",
    };

    public static string ToText(UnattendDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        using var stream = new MemoryStream();
        using (var writer = XmlWriter.Create(stream, CreateSettings()))
        {
            document.Xml.Save(writer);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
