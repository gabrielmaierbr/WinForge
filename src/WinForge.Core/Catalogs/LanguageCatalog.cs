namespace WinForge.Core.Catalogs;

/// <summary>
/// Idiomas de exibição e formatos mais usados. A lista final será filtrada pelos
/// idiomas realmente presentes na ISO (Etapa 2); não prometer idioma ausente.
/// </summary>
public static class LanguageCatalog
{
    public static IReadOnlyList<CatalogOption> All { get; } =
    [
        new("pt-BR", "Português (Brasil)"),
        new("pt-PT", "Português (Portugal)"),
        new("en-US", "English (United States)"),
        new("en-GB", "English (United Kingdom)"),
        new("es-ES", "Español (España)"),
        new("es-MX", "Español (México)"),
        new("fr-FR", "Français (France)"),
        new("de-DE", "Deutsch (Deutschland)"),
        new("it-IT", "Italiano (Italia)"),
    ];
}
