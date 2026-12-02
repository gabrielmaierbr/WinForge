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
}
