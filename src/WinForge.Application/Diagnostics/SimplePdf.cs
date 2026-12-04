using System.Globalization;
using System.Text;

namespace WinForge.Application.Diagnostics;

/// <summary>
/// PDF mínimo, só texto (Helvetica, WinAnsi), para o relatório de entrega. Lê o Markdown do relatório:
/// títulos (#, ##, ###), itens (- ), tabelas (| a | b |) e parágrafos. Sem dependências; páginas A4 com rodapé.
/// </summary>
public static class SimplePdf
{
    private const double PageWidth = 595;
    private const double PageHeight = 842;
    private const double Margin = 50;
    private const double FooterSize = 8;

    private sealed record Line(string Text, double Size, bool Bold, double Indent, double SpaceBefore);

    public static byte[] FromMarkdown(string markdown, string footer)
    {
        ArgumentNullException.ThrowIfNull(markdown);
        ArgumentNullException.ThrowIfNull(footer);
        var pages = Paginate(Layout(markdown));
        return Write(pages, footer);
    }

    private static List<Line> Layout(string markdown)
    {
        var lines = new List<Line>();
        var tableHeader = false;
        foreach (var raw in markdown.Replace("\r", string.Empty, StringComparison.Ordinal).Split('\n'))
        {
            var text = raw.TrimEnd();
            if (text.Length == 0)
            {
                tableHeader = false;
                continue;
            }

            if (text.StartsWith("### ", StringComparison.Ordinal))
            {
                Add(lines, Clean(text[4..]), 11, true, 0, 8);
            }
            else if (text.StartsWith("## ", StringComparison.Ordinal))
            {
                Add(lines, Clean(text[3..]), 13, true, 0, 14);
            }
            else if (text.StartsWith("# ", StringComparison.Ordinal))
            {
                Add(lines, Clean(text[2..]), 17, true, 0, 0);
            }
            else if (text.StartsWith('|'))
            {
                var cells = text.Trim('|').Split('|').Select(static c => Clean(c.Trim())).ToList();
                if (cells.All(static c => c.Length > 0 && c.All(static ch => ch is '-' or ':')))
                {
                    continue;
                }

                var first = !tableHeader;
                tableHeader = true;
                Add(lines, string.Join("  ·  ", cells.Where(static c => c.Length > 0)), 9, first, 8, first ? 4 : 1);
            }
            else if (text.StartsWith("- ", StringComparison.Ordinal))
            {
                Add(lines, "• " + Clean(text[2..]), 10, false, 8, 2);
            }
            else
            {
                Add(lines, Clean(text), 10, false, 0, 4);
            }
        }

        return lines;
    }

    /// <summary>Quebra o texto pela largura útil (largura aproximada da Helvetica).</summary>
    private static void Add(List<Line> lines, string text, double size, bool bold, double indent, double spaceBefore)
    {
        var max = PageWidth - (2 * Margin) - indent;
        var current = new StringBuilder();
        var hanging = text.StartsWith("• ", StringComparison.Ordinal) ? 9.0 : 0;
        var firstLine = true;
        foreach (var word in text.Split(' '))
        {
            var candidate = current.Length == 0 ? word : current + " " + word;
            if (current.Length > 0 && Width(candidate, size, bold) > max - (firstLine ? 0 : hanging))
            {
                lines.Add(new Line(current.ToString(), size, bold, indent + (firstLine ? 0 : hanging), firstLine ? spaceBefore : 0));
                firstLine = false;
                current.Clear().Append(word);
            }
            else
            {
                current.Clear().Append(candidate);
            }
        }

        lines.Add(new Line(current.ToString(), size, bold, indent + (firstLine ? 0 : hanging), firstLine ? spaceBefore : 0));
    }

    private static List<List<(Line Line, double Y)>> Paginate(List<Line> lines)
    {
        var pages = new List<List<(Line, double)>> { new() };
        var y = PageHeight - Margin;
        foreach (var line in lines)
        {
            var step = line.SpaceBefore + (line.Size * 1.35);
            if (y - step < Margin + 20 && pages[^1].Count > 0)
            {
                pages.Add([]);
                y = PageHeight - Margin;
                step = line.Size * 1.35;
            }

            y -= step;
            pages[^1].Add((line, y));
        }

        return pages;
    }

    private static byte[] Write(List<List<(Line Line, double Y)>> pages, string footer)
    {
        var inv = CultureInfo.InvariantCulture;
        var objects = new List<byte[]>();
        // 1 catálogo, 2 páginas, 3 fonte normal, 4 negrito; depois, por página: página e conteúdo.
        var kids = string.Join(" ", Enumerable.Range(0, pages.Count).Select(i => $"{5 + (2 * i)} 0 R"));
        objects.Add(Ascii("<< /Type /Catalog /Pages 2 0 R >>"));
        objects.Add(Ascii($"<< /Type /Pages /Kids [{kids}] /Count {pages.Count} >>"));
        objects.Add(Ascii("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>"));
        objects.Add(Ascii("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>"));
        for (var i = 0; i < pages.Count; i++)
        {
            var content = new StringBuilder();
            foreach (var (line, y) in pages[i])
            {
                content.Append(inv, $"BT /{(line.Bold ? "F2" : "F1")} {line.Size:0.##} Tf {Margin + line.Indent:0.##} {y:0.##} Td ({Escape(line.Text)}) Tj ET\n");
            }

            var foot = $"{footer} · página {i + 1} de {pages.Count}";
            content.Append(inv, $"0.45 g BT /F1 {FooterSize} Tf {Margin} {Margin - 20} Td ({Escape(foot)}) Tj ET\n");
            var stream = Ascii(content.ToString());
            objects.Add(Ascii($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {PageWidth} {PageHeight}] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents {6 + (2 * i)} 0 R >>"));
            objects.Add([.. Ascii($"<< /Length {stream.Length} >>\nstream\n"), .. stream, .. Ascii("endstream")]);
        }

        using var output = new MemoryStream();
        output.Write(Ascii("%PDF-1.4\n"));
        var offsets = new List<long>();
        for (var i = 0; i < objects.Count; i++)
        {
            offsets.Add(output.Position);
            output.Write(Ascii($"{i + 1} 0 obj\n"));
            output.Write(objects[i]);
            output.Write(Ascii("\nendobj\n"));
        }

        var xref = output.Position;
        var table = new StringBuilder();
        table.Append(inv, $"xref\n0 {objects.Count + 1}\n0000000000 65535 f \n");
        foreach (var offset in offsets)
        {
            table.Append(inv, $"{offset:D10} 00000 n \n");
        }

        table.Append(inv, $"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        output.Write(Ascii(table.ToString()));
        return output.ToArray();
    }

    /// <summary>Tira a marcação do Markdown que não vira formatação (negrito inline, crases).</summary>
    private static string Clean(string text) => text.Replace("**", string.Empty, StringComparison.Ordinal).Replace("`", string.Empty, StringComparison.Ordinal);

    /// <summary>Texto para string literal do PDF: WinAnsi em octal, parênteses e barra escapados.</summary>
    internal static string Escape(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var ch in text)
        {
            var b = ToWinAnsi(ch);
            switch (b)
            {
                case (byte)'(' or (byte)')' or (byte)'\\':
                    sb.Append('\\').Append((char)b);
                    break;
                case < 32 or > 126:
                    sb.Append('\\').Append(Convert.ToString(b, 8).PadLeft(3, '0'));
                    break;
                default:
                    sb.Append((char)b);
                    break;
            }
        }

        return sb.ToString();
    }

    internal static byte ToWinAnsi(char ch) => ch switch
    {
        >= ' ' and <= '~' => (byte)ch,
        >= ' ' and <= 'ÿ' => (byte)ch,
        '€' => 0x80,
        '‚' => 0x82,
        '„' => 0x84,
        '…' => 0x85,
        '‘' => 0x91,
        '’' => 0x92,
        '“' => 0x93,
        '”' => 0x94,
        '•' => 0x95,
        '–' => 0x96,
        '—' => 0x97,
        '™' => 0x99,
        '›' => 0x9B,
        '‹' => 0x8B,
        '✓' or '✔' => (byte)'v',
        '✗' or '✘' => (byte)'x',
        _ => (byte)'?',
    };

    /// <summary>Largura aproximada (pontos) na Helvetica: suficiente para quebrar as linhas sem estourar a margem.</summary>
    private static double Width(string text, double size, bool bold)
    {
        double units = 0;
        foreach (var ch in text)
        {
            units += ch switch
            {
                'i' or 'l' or 'j' or '.' or ',' or ':' or ';' or '\'' or '|' or '!' or 'I' => 0.28,
                'f' or 't' or 'r' or ' ' or '(' or ')' or '-' => 0.33,
                'm' or 'w' or 'M' or 'W' => 0.85,
                >= 'A' and <= 'Z' => 0.69,
                _ => 0.56,
            };
        }

        return units * size * (bold ? 1.06 : 1.0);
    }

    private static byte[] Ascii(string text) => Encoding.ASCII.GetBytes(text);
}
