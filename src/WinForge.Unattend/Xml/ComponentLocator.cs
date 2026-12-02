using System.Xml.Linq;
using static WinForge.Unattend.Xml.UnattendNames;

namespace WinForge.Unattend.Xml;

/// <summary>
/// Localiza componentes pela chave composta pass + name + processorArchitecture
/// (+ publicKeyToken quando presente). Nunca cria duplicados.
/// </summary>
public static class ComponentLocator
{
    public static XElement? Find(UnattendDocument document, string pass, string name, string architecture)
    {
        ArgumentNullException.ThrowIfNull(document);
        var settings = document.FindSettings(pass);
        return settings?.Elements(U("component")).FirstOrDefault(c => Matches(c, name, architecture));
    }

    public static XElement GetOrCreate(UnattendDocument document, string pass, string name, string architecture)
    {
        var existing = Find(document, pass, name, architecture);
        if (existing is not null)
        {
            return existing;
        }

        var component = new XElement(U("component"),
            new XAttribute("name", name),
            new XAttribute("processorArchitecture", architecture),
            new XAttribute("publicKeyToken", PublicKeyToken),
            new XAttribute("language", "neutral"),
            new XAttribute("versionScope", "nonSxS"));
        document.GetOrCreateSettings(pass).Add(component);
        return component;
    }

    private static bool Matches(XElement component, string name, string architecture)
    {
        if (!string.Equals((string?)component.Attribute("name"), name, StringComparison.Ordinal))
        {
            return false;
        }

        if (!string.Equals((string?)component.Attribute("processorArchitecture"), architecture, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var token = (string?)component.Attribute("publicKeyToken");
        return token is null || string.Equals(token, PublicKeyToken, StringComparison.OrdinalIgnoreCase);
    }
}
