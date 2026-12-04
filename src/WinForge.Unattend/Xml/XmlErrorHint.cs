using System.Globalization;
using System.Xml;

namespace WinForge.Unattend.Xml;

/// <summary>
/// Explica em português os erros de XML mais comuns em arquivos de resposta feitos à mão ou por outros geradores,
/// apontando linha e coluna. O caso típico é um "&amp;" (ex.: <c>&amp;&amp;</c> do cmd) dentro de um script fora de CDATA.
/// </summary>
public static class XmlErrorHint
{
    public static string Describe(string text, XmlException ex)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(ex);
        var line = ex.LineNumber.ToString(CultureInfo.InvariantCulture);
        var column = ex.LinePosition.ToString(CultureInfo.InvariantCulture);

        if (HasBareAmpersand(text, ex.LineNumber))
        {
            return $"XML inválido (linha {line}, coluna {column}): há um \"&\" sem escape (por exemplo \"&&\" de um comando do cmd). "
                + "No XML ele precisa ser escrito como \"&amp;\" ou o script precisa ficar dentro de <![CDATA[ ... ]]>. "
                + "O instalador do Windows também recusaria este arquivo.";
        }

        if (HasBareLessThan(text, ex.LineNumber))
        {
            return $"XML inválido (linha {line}, coluna {column}): há um \"<\" sem escape dentro de um texto ou script. "
                + "Escreva \"&lt;\" ou coloque o script dentro de <![CDATA[ ... ]]>. O instalador do Windows também recusaria este arquivo.";
        }

        return $"XML inválido ou recusado (linha {line}, coluna {column}): {ex.Message}";
    }

    /// <summary>A linha tem um "&amp;" que não inicia uma entidade válida (&amp;amp; &amp;lt; &amp;gt; &amp;quot; &amp;apos; &amp;#...;).</summary>
    internal static bool HasBareAmpersand(string text, int lineNumber)
    {
        var line = Line(text, lineNumber);
        for (var i = line.IndexOf('&', StringComparison.Ordinal); i >= 0; i = line.IndexOf('&', i + 1))
        {
            var rest = line.AsSpan(i + 1);
            var end = rest.IndexOf(';');
            if (end <= 0 || !IsEntity(rest[..end]))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasBareLessThan(string text, int lineNumber)
    {
        var line = Line(text, lineNumber);
        for (var i = line.IndexOf('<', StringComparison.Ordinal); i >= 0; i = line.IndexOf('<', i + 1))
        {
            var next = i + 1 < line.Length ? line[i + 1] : ' ';
            if (!(char.IsLetter(next) || next is '/' or '!' or '?' or '_'))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsEntity(ReadOnlySpan<char> name) =>
        name is "amp" or "lt" or "gt" or "quot" or "apos"
        || (name.Length > 1 && name[0] == '#' && (int.TryParse(name[1..], NumberStyles.None, CultureInfo.InvariantCulture, out _)
            || (name.Length > 2 && name[1] is 'x' or 'X' && int.TryParse(name[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _))));

    private static string Line(string text, int lineNumber)
    {
        if (lineNumber <= 0)
        {
            return string.Empty;
        }

        var lines = text.Split('\n');
        return lineNumber <= lines.Length ? lines[lineNumber - 1] : string.Empty;
    }
}
