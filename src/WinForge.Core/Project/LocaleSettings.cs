using WinForge.Core.Features;

namespace WinForge.Core.Project;

/// <summary>
/// Idioma, teclado e região (<c>locale.display</c>, <c>locale.keyboard</c>, <c>locale.region</c>).
/// <see cref="ChoiceMode.Preserve"/> não altera o XML; <see cref="ChoiceMode.Custom"/> grava os valores.
/// </summary>
/// <param name="Mode">Preserve ou Custom.</param>
/// <param name="UiLanguage">Idioma do Windows, ex.: <c>pt-BR</c>.</param>
/// <param name="InputLocales">Até 3 layouts; o primeiro é o padrão. Ex.: <c>0416:00010416</c> (ABNT2).</param>
/// <param name="SystemLocale">Localidade do sistema (programas não Unicode).</param>
/// <param name="UserLocale">Formatos regionais.</param>
/// <param name="GeoLocation">País ou região (GeoID, ex.: <c>32</c> = Brasil). Nulo = o Windows deduz do idioma.</param>
public sealed record LocaleSettings(
    ChoiceMode Mode,
    string? UiLanguage,
    IReadOnlyList<string> InputLocales,
    string? SystemLocale,
    string? UserLocale,
    string? GeoLocation = null)
{
    public const int MaxInputLocales = 3;

    public static LocaleSettings Preserve { get; } = new(ChoiceMode.Preserve, null, [], null, null);
}
