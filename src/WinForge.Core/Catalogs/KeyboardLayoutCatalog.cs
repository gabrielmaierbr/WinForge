namespace WinForge.Core.Catalogs;

/// <summary>
/// Layouts de teclado no formato do Windows <c>idioma:layout</c> (InputLocale).
/// ABNT e ABNT2 são layouts diferentes.
/// </summary>
public static class KeyboardLayoutCatalog
{
    public static IReadOnlyList<CatalogOption> All { get; } =
    [
        new("0416:00010416", "Português (Brasil) — ABNT2"),
        new("0416:00000416", "Português (Brasil) — ABNT"),
        new("0816:00000816", "Português (Portugal)"),
        new("0409:00000409", "Inglês (EUA)"),
        new("0409:00020409", "Inglês (EUA) — Internacional"),
        new("0809:00000809", "Inglês (Reino Unido)"),
        new("0c0a:0000040a", "Espanhol (Espanha)"),
        new("080a:0000080a", "Espanhol (América Latina)"),
        new("040c:0000040c", "Francês (França)"),
        new("0407:00000407", "Alemão (Alemanha)"),
        new("0410:00000410", "Italiano (Itália)"),
    ];

    /// <summary>Código do idioma (parte antes de ":") de cada idioma de exibição do <see cref="LanguageCatalog"/>.</summary>
    private static readonly Dictionary<string, string> LanguageIds = new(StringComparer.OrdinalIgnoreCase)
    {
        ["pt-BR"] = "0416",
        ["pt-PT"] = "0816",
        ["en-US"] = "0409",
        ["en-GB"] = "0809",
        ["es-ES"] = "0c0a",
        ["es-MX"] = "080a",
        ["fr-FR"] = "040c",
        ["de-DE"] = "0407",
        ["it-IT"] = "0410",
    };

    /// <summary>
    /// Teclado é só o layout: cada <c>idioma:layout</c> passa a usar o idioma do Windows escolhido
    /// (ex.: pt-BR + "Inglês (EUA) — Internacional" → <c>0416:00020409</c>). Com <c>0409:00020409</c> o Windows
    /// instalava o inglês como idioma extra, acima do português. Idioma desconhecido: mantém como está.
    /// </summary>
    public static IReadOnlyList<string> WithDisplayLanguage(IReadOnlyList<string> inputLocales, string? uiLanguage)
    {
        ArgumentNullException.ThrowIfNull(inputLocales);
        if (uiLanguage is null || !LanguageIds.TryGetValue(uiLanguage, out var language))
        {
            return inputLocales;
        }

        return [.. inputLocales
            .Select(l => l.IndexOf(':', StringComparison.Ordinal) is var at and > 0 ? language + l[at..] : l)
            .Distinct(StringComparer.OrdinalIgnoreCase)];
    }
}
