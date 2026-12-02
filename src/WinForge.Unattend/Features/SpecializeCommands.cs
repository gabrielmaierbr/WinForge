using System.Globalization;
using System.Xml.Linq;
using WinForge.Unattend.Xml;
using static WinForge.Unattend.Xml.UnattendNames;

namespace WinForge.Unattend.Features;

/// <summary>
/// RunSynchronousCommand próprios do WinForge no specialize, identificados pela descrição.
/// Idempotente: substitui o próprio comando e nunca altera comandos de terceiros.
/// </summary>
public static class SpecializeCommands
{
    private const string Deployment = "Microsoft-Windows-Deployment";

    public static string PowerShellFile(string relativeScript) =>
        "powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"" + DeploymentPaths.OnTarget(relativeScript) + "\"";

    public static void Upsert(FeatureCompilationContext context, string description, string commandPath)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.Document.EnsureWcmNamespace();
        var existing = Find(context.Document, context.Architecture, description);
        var component = ComponentLocator.GetOrCreate(context.Document, Passes.Specialize, Deployment, context.Architecture);
        var list = XmlPath.GetOrCreate(component, "RunSynchronous");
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
        Find(context.Document, context.Architecture, description)?.Remove();
    }

    private static XElement? Find(UnattendDocument document, string architecture, string description) =>
        ComponentLocator.Find(document, Passes.Specialize, Deployment, architecture)?
            .Element(U("RunSynchronous"))?
            .Elements(U("RunSynchronousCommand"))
            .FirstOrDefault(c => (string?)c.Element(U("Description")) == description);
}
