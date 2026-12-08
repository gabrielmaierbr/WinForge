using System.Xml.Linq;
using WinForge.Core.Catalogs;
using WinForge.Core.Features;
using WinForge.Core.Project;
using WinForge.Unattend.Xml;
using static WinForge.Unattend.Xml.UnattendNames;

namespace WinForge.Unattend.Features.Handlers;

/// <summary>
/// <c>locale.display</c>, <c>locale.keyboard</c>, <c>locale.region</c>: grava em
/// windowsPE (International-Core-WinPE) e oobeSystem (International-Core).
/// </summary>
public sealed class LocaleFeatureHandler : IFeatureHandler
{
    public string Id => "locale";

    public void Apply(FeatureCompilationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var locale = context.Project.Locale;
        if (locale.Mode == ChoiceMode.Preserve)
        {
            return;
        }

        var winPe = ComponentLocator.GetOrCreate(context.Document, Passes.WindowsPE, Components.InternationalCoreWinPE, context.Architecture);
        XmlPath.SetValue(winPe, locale.UiLanguage!, "SetupUILanguage", "UILanguage");
        Write(winPe, locale);

        var oobe = ComponentLocator.GetOrCreate(context.Document, Passes.OobeSystem, Components.InternationalCore, context.Architecture);
        Write(oobe, locale);
    }

    private static void Write(XElement component, LocaleSettings locale)
    {
        XmlPath.SetValue(component, string.Join(';', KeyboardLayoutCatalog.WithDisplayLanguage(locale.InputLocales, locale.UiLanguage)), "InputLocale");
        XmlPath.SetValue(component, locale.SystemLocale!, "SystemLocale");
        XmlPath.SetValue(component, locale.UiLanguage!, "UILanguage");
        XmlPath.SetValue(component, locale.UserLocale!, "UserLocale");
    }
}
