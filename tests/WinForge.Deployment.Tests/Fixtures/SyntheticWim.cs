using System.Buffers.Binary;
using System.Text;

namespace WinForge.Deployment.Tests.Fixtures;

/// <summary>Gera um arquivo com cabeçalho WIM mínimo + recurso XML (sem dados de imagem reais).</summary>
internal static class SyntheticWim
{
    public const string TwoEditionsXml = """
        <WIM>
          <TOTALBYTES>123</TOTALBYTES>
          <IMAGE INDEX="2">
            <NAME>Windows 11 Pro</NAME>
            <DISPLAYNAME>Windows 11 Pro</DISPLAYNAME>
            <WINDOWS>
              <ARCH>9</ARCH>
              <EDITIONID>Professional</EDITIONID>
              <LANGUAGES><LANGUAGE>pt-BR</LANGUAGE><DEFAULT>pt-BR</DEFAULT></LANGUAGES>
              <VERSION><MAJOR>10</MAJOR><MINOR>0</MINOR><BUILD>26300</BUILD><SPBUILD>9457</SPBUILD></VERSION>
            </WINDOWS>
            <TOTALBYTES>20000000000</TOTALBYTES>
          </IMAGE>
          <IMAGE INDEX="1">
            <NAME>Windows 10 Home</NAME>
            <WINDOWS>
              <ARCH>12</ARCH>
              <EDITIONID>Core</EDITIONID>
              <LANGUAGES><LANGUAGE>en-US</LANGUAGE><LANGUAGE>pt-BR</LANGUAGE><DEFAULT>en-US</DEFAULT></LANGUAGES>
              <VERSION><MAJOR>10</MAJOR><MINOR>0</MINOR><BUILD>19045</BUILD></VERSION>
            </WINDOWS>
          </IMAGE>
        </WIM>
        """;

    public static byte[] Build(string xml, bool validMagic = true, long? overrideXmlSize = null)
    {
        var xmlBytes = Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes(xml)).ToArray();
        var header = new byte[208];
        (validMagic ? "MSWIM\0\0\0"u8 : "NOTWIM\0\0"u8).CopyTo(header);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(8), 208);
        var size = (ulong)(overrideXmlSize ?? xmlBytes.Length);
        BinaryPrimitives.WriteUInt64LittleEndian(header.AsSpan(72), size);
        BinaryPrimitives.WriteInt64LittleEndian(header.AsSpan(80), 208);
        BinaryPrimitives.WriteInt64LittleEndian(header.AsSpan(88), xmlBytes.Length);
        return [.. header, .. xmlBytes];
    }
}
