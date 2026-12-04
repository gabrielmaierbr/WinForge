using System.Net;
using System.Text;
using System.Text.Json;

namespace WinForge.Core.UserData;

/// <summary>
/// Favoritos dos navegadores Chromium (arquivo <c>Bookmarks</c>, JSON). Converte para o HTML padrão de favoritos
/// (formato Netscape), que todo navegador importa — inclusive o Firefox.
/// </summary>
public static class ChromiumBookmarks
{
    /// <summary>Quantos favoritos (links) o arquivo tem, sem contar pastas.</summary>
    public static int Count(string json)
    {
        using var document = Parse(json);
        return Roots(document.RootElement).Sum(static root => CountNode(root.Node));
    }

    public static string ToNetscapeHtml(string json, string title)
    {
        using var document = Parse(json);
        var html = new StringBuilder();
        html.Append("<!DOCTYPE NETSCAPE-Bookmark-file-1>\n")
            .Append("<META HTTP-EQUIV=\"Content-Type\" CONTENT=\"text/html; charset=UTF-8\">\n")
            .Append("<TITLE>").Append(WebUtility.HtmlEncode(title)).Append("</TITLE>\n")
            .Append("<H1>").Append(WebUtility.HtmlEncode(title)).Append("</H1>\n")
            .Append("<DL><p>\n");
        foreach (var (name, node, isToolbar) in Roots(document.RootElement))
        {
            if (CountNode(node) == 0)
            {
                continue;
            }

            WriteFolder(html, node, name, 1, isToolbar);
        }

        html.Append("</DL><p>\n");
        return html.ToString();
    }

    private static JsonDocument Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 256 });
        if (document.RootElement.ValueKind != JsonValueKind.Object || !document.RootElement.TryGetProperty("roots", out _))
        {
            document.Dispose();
            throw new JsonException("Arquivo de favoritos sem 'roots'.");
        }

        return document;
    }

    private static IEnumerable<(string Name, JsonElement Node, bool IsToolbar)> Roots(JsonElement root)
    {
        var roots = root.GetProperty("roots");
        foreach (var (key, label) in new[] { ("bookmark_bar", "Barra de favoritos"), ("other", "Outros favoritos"), ("synced", "Favoritos do celular") })
        {
            if (roots.TryGetProperty(key, out var node) && node.ValueKind == JsonValueKind.Object)
            {
                yield return (label, node, key == "bookmark_bar");
            }
        }
    }

    private static int CountNode(JsonElement node)
    {
        if (Type(node) == "url")
        {
            return 1;
        }

        return node.TryGetProperty("children", out var children) && children.ValueKind == JsonValueKind.Array
            ? children.EnumerateArray().Sum(CountNode)
            : 0;
    }

    private static void WriteFolder(StringBuilder html, JsonElement node, string name, int depth, bool isToolbar)
    {
        var indent = new string(' ', depth * 4);
        html.Append(indent).Append("<DT><H3");
        AppendDate(html, " ADD_DATE", node, "date_added");
        if (isToolbar)
        {
            html.Append(" PERSONAL_TOOLBAR_FOLDER=\"true\"");
        }

        html.Append('>').Append(WebUtility.HtmlEncode(name)).Append("</H3>\n")
            .Append(indent).Append("<DL><p>\n");
        if (node.TryGetProperty("children", out var children) && children.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in children.EnumerateArray())
            {
                if (Type(child) == "url")
                {
                    var url = Text(child, "url");
                    if (url.Length == 0)
                    {
                        continue;
                    }

                    html.Append(indent).Append("    <DT><A HREF=\"").Append(WebUtility.HtmlEncode(url)).Append('"');
                    AppendDate(html, " ADD_DATE", child, "date_added");
                    html.Append('>').Append(WebUtility.HtmlEncode(Text(child, "name") is { Length: > 0 } title ? title : url)).Append("</A>\n");
                }
                else if (Type(child) == "folder")
                {
                    WriteFolder(html, child, Text(child, "name"), depth + 1, isToolbar: false);
                }
            }
        }

        html.Append(indent).Append("</DL><p>\n");
    }

    private static string Type(JsonElement node) => Text(node, "type");

    private static string Text(JsonElement node, string property) =>
        node.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : string.Empty;

    /// <summary>Chromium conta microssegundos desde 1601; o HTML usa segundos desde 1970.</summary>
    private static void AppendDate(StringBuilder html, string attribute, JsonElement node, string property)
    {
        if (long.TryParse(Text(node, property), out var micro) && micro > 11_644_473_600_000_000)
        {
            html.Append(attribute).Append("=\"").Append((micro - 11_644_473_600_000_000) / 1_000_000).Append('"');
        }
    }
}
