using System.Xml.Linq;
using static WinForge.Unattend.Xml.UnattendNames;

namespace WinForge.Unattend.Xml;

/// <summary>Helpers para elementos no namespace do unattend.</summary>
public static class XmlPath
{
    /// <summary>Obtém ou cria o caminho de elementos filhos (primeira ocorrência de cada nível).</summary>
    public static XElement GetOrCreate(XElement parent, params string[] path)
    {
        ArgumentNullException.ThrowIfNull(parent);
        var current = parent;
        foreach (var segment in path)
        {
            var next = current.Element(U(segment));
            if (next is null)
            {
                next = new XElement(U(segment));
                current.Add(next);
            }

            current = next;
        }

        return current;
    }

    /// <summary>Define o valor de texto do caminho, criando o que faltar.</summary>
    public static void SetValue(XElement parent, string value, params string[] path) =>
        GetOrCreate(parent, path).Value = value;
}
