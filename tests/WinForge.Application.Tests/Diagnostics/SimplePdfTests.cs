using System.Text;
using WinForge.Application.Diagnostics;

namespace WinForge.Application.Tests.Diagnostics;

public sealed class SimplePdfTests
{
    private static string Ascii(byte[] pdf) => Encoding.ASCII.GetString(pdf);

    [Fact]
    public void FromMarkdown_ValidStructure()
    {
        var text = Ascii(SimplePdf.FromMarkdown("# Relatório\n\n- **Item:** valor (x)\n", "WinForge"));

        Assert.StartsWith("%PDF-1.4", text, StringComparison.Ordinal);
        Assert.EndsWith("%%EOF\n", text, StringComparison.Ordinal);
        Assert.Contains("/WinAnsiEncoding", text, StringComparison.Ordinal);
        Assert.Contains(@"(Relat\363rio) Tj", text, StringComparison.Ordinal);
        Assert.Contains(@"Item: valor \(x\)", text, StringComparison.Ordinal);
        Assert.DoesNotContain("**", text, StringComparison.Ordinal);
    }

    [Fact]
    public void FromMarkdown_XrefOffsetsPointToObjects()
    {
        var pdf = SimplePdf.FromMarkdown("# A\n\ntexto", "rodapé");
        var text = Ascii(pdf);
        var xref = int.Parse(text[(text.LastIndexOf("startxref\n", StringComparison.Ordinal) + 10)..].Split('\n')[0], System.Globalization.CultureInfo.InvariantCulture);
        var entries = text[xref..].Split('\n').Skip(3).TakeWhile(static l => l.EndsWith(" n ", StringComparison.Ordinal)).ToList();

        for (var i = 0; i < entries.Count; i++)
        {
            var offset = int.Parse(entries[i][..10], System.Globalization.CultureInfo.InvariantCulture);
            Assert.StartsWith($"{i + 1} 0 obj", text[offset..], StringComparison.Ordinal);
        }
    }

    [Fact]
    public void FromMarkdown_LongContent_ManyPages()
    {
        var markdown = string.Join('\n', Enumerable.Range(0, 200).Select(static i => $"- Linha {i} com um texto razoavelmente comprido para ocupar espaço na página"));

        var text = Ascii(SimplePdf.FromMarkdown(markdown, "WinForge"));

        var count = int.Parse(System.Text.RegularExpressions.Regex.Match(text, @"/Count (\d+)").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        Assert.True(count >= 3, $"{count} páginas");
        Assert.Contains($"gina {count} de {count}", text, StringComparison.Ordinal);
    }

    [Fact]
    public void FromMarkdown_TableSeparatorSkipped()
    {
        var text = Ascii(SimplePdf.FromMarkdown("| A | B |\n|---|---|\n| 1 | 2 |", "x"));

        Assert.DoesNotContain("---", text, StringComparison.Ordinal);
        Assert.Contains(@"(1  \267  2) Tj", text, StringComparison.Ordinal);
    }
}
