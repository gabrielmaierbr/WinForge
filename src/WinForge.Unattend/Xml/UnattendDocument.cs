using System.Xml.Linq;
using static WinForge.Unattend.Xml.UnattendNames;

namespace WinForge.Unattend.Xml;

/// <summary>
/// Arquivo de resposta em memória. Preserva comentários, componentes desconhecidos
/// e extensões; só os elementos gerenciados são alterados.
/// </summary>
public sealed class UnattendDocument
{
    private static readonly string[] PassOrder =
    [
        Passes.WindowsPE, Passes.OfflineServicing, Passes.Generalize, Passes.Specialize,
        Passes.AuditSystem, Passes.AuditUser, Passes.OobeSystem,
    ];

    internal UnattendDocument(XDocument xml) => Xml = xml;

    public XDocument Xml { get; }

    public XElement Root => Xml.Root ?? throw new UnattendFormatException("Documento sem elemento raiz.");

    public static UnattendDocument CreateEmpty() =>
        new(new XDocument(
            new XDeclaration("1.0", "utf-8", null),
            new XElement(U("unattend"),
                new XAttribute(XNamespace.Xmlns + "wcm", Wcm.NamespaceName),
                new XAttribute(XNamespace.Xmlns + "xsi", Xsi.NamespaceName))));

    /// <summary>Cópia profunda; o compilador nunca altera o documento de origem.</summary>
    public UnattendDocument Clone() => new(new XDocument(Xml));

    /// <summary>Declara <c>xmlns:wcm</c> na raiz se faltar, para atributos <c>wcm:action</c> legíveis.</summary>
    public void EnsureWcmNamespace()
    {
        var declared = Root.Attributes()
            .Any(a => a.IsNamespaceDeclaration && a.Value == Wcm.NamespaceName);
        if (!declared)
        {
            Root.Add(new XAttribute(XNamespace.Xmlns + "wcm", Wcm.NamespaceName));
        }
    }

    public XElement? FindSettings(string pass) =>
        Root.Elements(U("settings")).FirstOrDefault(s => (string?)s.Attribute("pass") == pass);

    public XElement GetOrCreateSettings(string pass)
    {
        var settings = FindSettings(pass);
        if (settings is not null)
        {
            return settings;
        }

        settings = new XElement(U("settings"), new XAttribute("pass", pass));

        // Ordem canônica do Windows SIM; passes desconhecidos ficam onde estão.
        var order = Array.IndexOf(PassOrder, pass);
        var next = order < 0
            ? null
            : Root.Elements(U("settings")).FirstOrDefault(s => Array.IndexOf(PassOrder, (string?)s.Attribute("pass")) > order);

        if (next is not null)
        {
            next.AddBeforeSelf(settings);
        }
        else
        {
            var last = Root.Elements(U("settings")).LastOrDefault();
            if (last is not null)
            {
                last.AddAfterSelf(settings);
            }
            else
            {
                Root.AddFirst(settings);
            }
        }

        return settings;
    }
}
