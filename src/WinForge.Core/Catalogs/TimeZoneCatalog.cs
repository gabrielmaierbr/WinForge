namespace WinForge.Core.Catalogs;

/// <summary>
/// Fusos horários com IDs do Windows (ex.: <c>E. South America Standard Time</c>),
/// lidos do sistema e ordenados por deslocamento UTC. Nomes IANA não entram.
/// </summary>
public static class TimeZoneCatalog
{
    public static IReadOnlyList<CatalogOption> GetWindowsTimeZones() =>
        [.. TimeZoneInfo.GetSystemTimeZones()
            .Where(static tz => TimeZoneInfo.TryConvertWindowsIdToIanaId(tz.Id, out _))
            .OrderBy(static tz => tz.BaseUtcOffset)
            .ThenBy(static tz => tz.DisplayName, StringComparer.CurrentCulture)
            .Select(static tz => new CatalogOption(tz.Id, tz.DisplayName))];
}
