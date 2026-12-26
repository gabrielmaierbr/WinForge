namespace WinForge.Core.Catalogs;

/// <summary>
/// Fusos horários com IDs do Windows (ex.: <c>E. South America Standard Time</c>),
/// lidos do sistema e ordenados por deslocamento UTC. Nomes IANA não entram.
/// </summary>
public static class TimeZoneCatalog
{
    public static IReadOnlyList<CatalogOption> GetWindowsTimeZones() =>
        [.. TimeZoneInfo.GetSystemTimeZones()
            .Where(static tz => IsWindowsId(tz.Id))
            .OrderBy(static tz => tz.BaseUtcOffset)
            .ThenBy(static tz => tz.DisplayName, StringComparer.CurrentCulture)
            .Select(static tz => new CatalogOption(tz.Id, tz.DisplayName))];

    /// <summary>
    /// ID de fuso do Windows. Fusos novos (ex.: <c>Alberta Standard Time</c>) chegam pelo Windows Update antes de
    /// terem par IANA: valem quando este Windows os conhece.
    /// </summary>
    public static bool IsWindowsId(string id) =>
        TimeZoneInfo.TryConvertWindowsIdToIanaId(id, out _)
        || (!id.Contains('/', StringComparison.Ordinal)
            && TimeZoneInfo.GetSystemTimeZones().Any(tz => string.Equals(tz.Id, id, StringComparison.OrdinalIgnoreCase)));
}
