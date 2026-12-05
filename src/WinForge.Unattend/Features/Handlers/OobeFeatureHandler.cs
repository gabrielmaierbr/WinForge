using System.Globalization;
using System.Xml.Linq;
using WinForge.Unattend.Xml;
using static WinForge.Unattend.Xml.UnattendNames;

namespace WinForge.Unattend.Features.Handlers;

/// <summary>
/// Telas da instalação:
/// <list type="bullet">
/// <item>Termos de licença aceitos sempre (windowsPE <c>UserData/AcceptEula</c> e oobeSystem <c>OOBE/HideEULAPage</c>).</item>
/// <item>Perguntas de privacidade respondidas (<c>OOBE/ProtectYourPC = 3</c>) quando o usuário escolhe pulá-las.</item>
/// <item>Primeiro logon desfaz o bloqueio do Windows Update da instalação (<see cref="SetupUpdatesBlock"/>).</item>
/// </list>
/// </summary>
public sealed class OobeFeatureHandler : IFeatureHandler
{
    public string Id => "oobe";

    public void Apply(FeatureCompilationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var setup = ComponentLocator.GetOrCreate(context.Document, Passes.WindowsPE, Components.Setup, context.Architecture);
        XmlPath.SetValue(setup, "true", "UserData", "AcceptEula");

        var shell = ComponentLocator.GetOrCreate(context.Document, Passes.OobeSystem, Components.ShellSetup, context.Architecture);
        XmlPath.SetValue(shell, "true", "OOBE", "HideEULAPage");

        var security = context.Project.Security;
        if (security.SkipPrivacyQuestions)
        {
            // 3 = não enviar nada opcional; as respostas reais vêm das opções de privacidade (registro).
            XmlPath.SetValue(shell, "3", "OOBE", "ProtectYourPC");
        }

        if (security.SkipSetupUpdates)
        {
            UpsertFirstLogon(context, shell, SetupUpdatesBlock.CleanupDescription, SetupUpdatesBlock.CleanupCommand);
        }
        else
        {
            FindFirstLogon(shell, SetupUpdatesBlock.CleanupDescription)?.Remove();
        }
    }

    private static void UpsertFirstLogon(FeatureCompilationContext context, XElement shell, string description, string commandLine)
    {
        context.Document.EnsureWcmNamespace();
        var list = XmlPath.GetOrCreate(shell, "FirstLogonCommands");
        var existing = FindFirstLogon(shell, description);
        var order = existing is not null
            ? (string?)existing.Element(U("Order")) ?? "1"
            : (list.Elements(U("SynchronousCommand"))
                .Select(static c => int.TryParse((string?)c.Element(U("Order")), CultureInfo.InvariantCulture, out var n) ? n : 0)
                .DefaultIfEmpty(0).Max() + 1).ToString(CultureInfo.InvariantCulture);
        var command = new XElement(U("SynchronousCommand"),
            new XAttribute(Wcm + "action", "add"),
            new XElement(U("Order"), order),
            new XElement(U("CommandLine"), commandLine),
            new XElement(U("Description"), description));
        if (existing is not null)
        {
            existing.ReplaceWith(command);
        }
        else
        {
            list.Add(command);
        }
    }

    private static XElement? FindFirstLogon(XElement shell, string description) =>
        shell.Element(U("FirstLogonCommands"))?.Elements(U("SynchronousCommand"))
            .FirstOrDefault(c => (string?)c.Element(U("Description")) == description);
}
