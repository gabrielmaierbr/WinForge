namespace WinForge.Core.Catalogs;

/// <summary>
/// País ou região (local de residência do Windows). <see cref="CatalogOption.Id"/> é o GeoID usado por
/// <c>Set-WinHomeLocation</c>. Valores conferidos no unattend-generator de C. Schneegans.
/// </summary>
public static class RegionCatalog
{
    public static IReadOnlyList<CatalogOption> All { get; } =
    [
        new("32", "Brasil"),
        new("193", "Portugal"),
        new("9", "Angola"),
        new("168", "Moçambique"),
        new("11", "Argentina"),
        new("26", "Bolívia"),
        new("46", "Chile"),
        new("51", "Colômbia"),
        new("185", "Paraguai"),
        new("187", "Peru"),
        new("246", "Uruguai"),
        new("249", "Venezuela"),
        new("166", "México"),
        new("244", "Estados Unidos"),
        new("39", "Canadá"),
        new("242", "Reino Unido"),
        new("68", "Irlanda"),
        new("217", "Espanha"),
        new("84", "França"),
        new("94", "Alemanha"),
        new("118", "Itália"),
        new("176", "Países Baixos"),
        new("223", "Suíça"),
        new("122", "Japão"),
        new("12", "Austrália"),
    ];

    /// <summary>Região que acompanha o idioma (ex.: pt-BR → Brasil).</summary>
    public static string? ForLanguage(string? language) => language?.ToUpperInvariant() switch
    {
        "PT-BR" => "32",
        "PT-PT" => "193",
        "EN-US" => "244",
        "EN-GB" => "242",
        "ES-ES" => "217",
        "ES-MX" => "166",
        "FR-FR" => "84",
        "DE-DE" => "94",
        "IT-IT" => "118",
        _ => null,
    };
}
