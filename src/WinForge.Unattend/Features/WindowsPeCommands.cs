using System.Globalization;
using System.Xml.Linq;
using WinForge.Unattend.Xml;
using static WinForge.Unattend.Xml.UnattendNames;

namespace WinForge.Unattend.Features;

/// <summary>
/// RunSynchronousCommand próprios do WinForge no windowsPE (Microsoft-Windows-Setup), identificados pela descrição.
/// Idempotente como <see cref="SpecializeCommands"/>; comandos de terceiros ficam intactos.
/// </summary>
public static class WindowsPeCommands
{
    public static void Upsert(FeatureCompilationContext context, string description, string commandPath)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.Document.EnsureWcmNamespace();
        var setup = ComponentLocator.GetOrCreate(context.Document, Passes.WindowsPE, Components.Setup, context.Architecture);
        var list = XmlPath.GetOrCreate(setup, "RunSynchronous");
        var existing = Find(list, description);
        var order = existing is not null
            ? (string?)existing.Element(U("Order")) ?? "1"
            : (list.Elements(U("RunSynchronousCommand"))
                .Select(static c => int.TryParse((string?)c.Element(U("Order")), CultureInfo.InvariantCulture, out var n) ? n : 0)
                .DefaultIfEmpty(0).Max() + 1).ToString(CultureInfo.InvariantCulture);

        var command = new XElement(U("RunSynchronousCommand"),
            new XAttribute(Wcm + "action", "add"),
            new XElement(U("Order"), order),
            new XElement(U("Description"), description),
            new XElement(U("Path"), commandPath));

        if (existing is not null)
        {
            existing.ReplaceWith(command);
        }
        else
        {
            list.Add(command);
        }
    }

    public static void Remove(FeatureCompilationContext context, string description)
    {
        ArgumentNullException.ThrowIfNull(context);
        var list = ComponentLocator.Find(context.Document, Passes.WindowsPE, Components.Setup, context.Architecture)?.Element(U("RunSynchronous"));
        if (list is null)
        {
            return;
        }

        Find(list, description)?.Remove();
        if (!list.HasElements)
        {
            list.Remove();
        }
    }

    private static XElement? Find(XElement list, string description) =>
        list.Elements(U("RunSynchronousCommand")).FirstOrDefault(c => (string?)c.Element(U("Description")) == description);
}
