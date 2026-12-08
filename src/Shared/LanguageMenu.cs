using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using WinForge.Core.Localization;

namespace WinForge.Shared;

/// <summary>
/// Menu do botão de idioma na barra de título (Studio, Setup Center e Drivers). Cada idioma aparece no próprio idioma
/// (English, Español, Português (Brasil)), sem tradução: quem não lê o idioma atual ainda acha o seu. A escolha vale na hora e
/// fica salva para os três apps.
/// </summary>
internal static class LanguageMenu
{
    public static void Show(FrameworkElement target)
    {
        var menu = new ContextMenu { PlacementTarget = target, Placement = PlacementMode.Bottom };
        UiText.SetSkip(menu, true);
        foreach (var (language, label) in new[] { (UiLanguage.English, "English"), (UiLanguage.Spanish, "Español"), (UiLanguage.Portuguese, "Português (Brasil)") })
        {
            var item = new MenuItem
            {
                Header = label,
                IsCheckable = true,
                IsChecked = Localizer.Current == language,
            };
            item.Click += (_, _) => Localizer.Choose(language);
            menu.Items.Add(item);
        }

        menu.IsOpen = true;
    }
}
