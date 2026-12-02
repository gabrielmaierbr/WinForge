using System.Globalization;
using System.Xml.Linq;
using WinForge.Unattend.Xml;
using static WinForge.Unattend.Xml.UnattendNames;

namespace WinForge.Unattend.Features.Handlers;

/// <summary>
/// <c>windows.edition</c>: instala a edição escolhida na ISO pelo índice
/// (windowsPE / Microsoft-Windows-Setup / ImageInstall / OSImage / InstallFrom / MetaData).
/// Sem edição escolhida, preserva o XML.
/// </summary>
public sealed class EditionFeatureHandler : IFeatureHandler
{
    public const string IndexKey = "/IMAGE/INDEX";

    public string Id => "windows.edition";

    public void Apply(FeatureCompilationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var index = context.Project.SourceIso.ImageIndex;
        if (index is null)
        {
            return;
        }

        context.Document.EnsureWcmNamespace();
        var setup = ComponentLocator.GetOrCreate(context.Document, Passes.WindowsPE, Components.Setup, context.Architecture);
        var installFrom = XmlPath.GetOrCreate(setup, "ImageInstall", "OSImage", "InstallFrom");
        installFrom.Elements(U("MetaData")).Remove();
        installFrom.Add(new XElement(U("MetaData"),
            new XAttribute(Wcm + "action", "add"),
            new XElement(U("Key"), IndexKey),
            new XElement(U("Value"), index.Value.ToString(CultureInfo.InvariantCulture))));
    }
}
