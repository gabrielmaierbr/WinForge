using System.Globalization;
using System.Xml.Linq;
using WinForge.Core.Images;
using WinForge.Core.Validation;
using WinForge.Unattend.Xml;
using static WinForge.Unattend.Xml.UnattendNames;

namespace WinForge.Unattend.Features.Handlers;

/// <summary>
/// <c>windows.edition</c>: instala a edição escolhida na ISO pelo índice
/// (windowsPE / Microsoft-Windows-Setup / ImageInstall / OSImage / InstallFrom / MetaData).
/// Também grava a chave em UserData/ProductKey (WillShowUI = OnError), como no unattend-generator de
/// C. Schneegans: a chave genérica da edição só escolhe a edição (não ativa); a chave do usuário, quando
/// informada, escolhe e ativa (também em specialize/Shell-Setup/ProductKey).
/// Sem edição escolhida nem chave, preserva o XML.
/// </summary>
public sealed class EditionFeatureHandler : IFeatureHandler
{
    public const string IndexKey = "/IMAGE/INDEX";

    public string Id => "windows.edition";

    public void Apply(FeatureCompilationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var index = context.Project.SourceIso.ImageIndex;
        var userKey = context.Secrets.ProductKey;
        if (index is null && userKey is null)
        {
            return;
        }

        var setup = ComponentLocator.GetOrCreate(context.Document, Passes.WindowsPE, Components.Setup, context.Architecture);
        ApplyProductKey(context, setup, userKey);
        if (index is null)
        {
            return;
        }

        context.Document.EnsureWcmNamespace();
        var installFrom = XmlPath.GetOrCreate(setup, "ImageInstall", "OSImage", "InstallFrom");
        installFrom.Elements(U("MetaData")).Remove();
        installFrom.Add(new XElement(U("MetaData"),
            new XAttribute(Wcm + "action", "add"),
            new XElement(U("Key"), IndexKey),
            new XElement(U("Value"), index.Value.ToString(CultureInfo.InvariantCulture))));
    }

    private static void ApplyProductKey(FeatureCompilationContext context, XElement setup, string? userKey)
    {
        string? key;
        if (userKey is not null)
        {
            key = WindowsEditionKeys.NormalizeProductKey(userKey);
            if (key is null)
            {
                context.Report(new ValidationIssue("edition.productKey.invalid", "edition",
                    "A chave do Windows deve ter o formato XXXXX-XXXXX-XXXXX-XXXXX-XXXXX.", ValidationSeverity.Error));
                return;
            }

            var shell = ComponentLocator.GetOrCreate(context.Document, Passes.Specialize, Components.ShellSetup, context.Architecture);
            XmlPath.SetValue(shell, key, "ProductKey");
            context.Report(new ValidationIssue("edition.productKeyInMedia", "edition",
                "A chave do Windows vai na ISO em texto puro. Guarde a ISO e o pendrive em local seguro.", ValidationSeverity.Warning));
        }
        else
        {
            key = WindowsEditionKeys.GenericKeyFor(context.Project.Target.Edition);
            if (key is null)
            {
                return;
            }
        }

        XmlPath.SetValue(setup, key, "UserData", "ProductKey", "Key");
        XmlPath.SetValue(setup, "OnError", "UserData", "ProductKey", "WillShowUI");
    }
}
