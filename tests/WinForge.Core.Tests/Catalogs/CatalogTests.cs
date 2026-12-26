using WinForge.Core.Catalogs;
using WinForge.Core.Features;
using WinForge.Core.Project;

namespace WinForge.Core.Tests.Catalogs;

public class CatalogTests
{
    [Fact]
    public void KeyboardLayouts_AllPassProjectValidation()
    {
        foreach (var layout in KeyboardLayoutCatalog.All)
        {
            var project = new WinForgeProject
            {
                Locale = new LocaleSettings(ChoiceMode.Custom, "pt-BR", [layout.Id], "pt-BR", "pt-BR"),
            };

            Assert.True(ProjectValidator.Validate(project).IsValid, layout.Id);
        }
    }

    [Fact]
    public void Languages_AllPassProjectValidation()
    {
        foreach (var language in LanguageCatalog.All)
        {
            var project = new WinForgeProject
            {
                Locale = new LocaleSettings(ChoiceMode.Custom, language.Id, ["0409:00000409"], language.Id, language.Id),
            };

            Assert.True(ProjectValidator.Validate(project).IsValid, language.Id);
        }
    }

    [Fact]
    public void Catalogs_HaveNoDuplicateIds()
    {
        Assert.Equal(KeyboardLayoutCatalog.All.Count, KeyboardLayoutCatalog.All.Select(static o => o.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(LanguageCatalog.All.Count, LanguageCatalog.All.Select(static o => o.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void Keyboards_AbntAndAbnt2_AreDistinct()
    {
        Assert.Contains(KeyboardLayoutCatalog.All, static o => o.Id == "0416:00010416" && o.DisplayName.Contains("ABNT2", StringComparison.Ordinal));
        Assert.Contains(KeyboardLayoutCatalog.All, static o => o.Id == "0416:00000416");
    }

    [Fact]
    public void TimeZones_TodosOsFusosDesteWindowsAparecem() =>
        Assert.Equal(TimeZoneInfo.GetSystemTimeZones().Count, TimeZoneCatalog.GetWindowsTimeZones().Count);

    [Theory]
    [InlineData("E. South America Standard Time", true)]
    [InlineData("America/Sao_Paulo", false)]
    [InlineData("Fuso Inventado", false)]
    public void TimeZones_IsWindowsId_RecusaIanaEDesconhecido(string id, bool expected) =>
        Assert.Equal(expected, TimeZoneCatalog.IsWindowsId(id));

    [Fact]
    public void TimeZones_ContainBrasiliaAndOnlyValidWindowsIds()
    {
        var zones = TimeZoneCatalog.GetWindowsTimeZones();

        Assert.Contains(zones, static z => z.Id == "E. South America Standard Time");
        Assert.DoesNotContain(zones, static z => z.Id.Contains('/', StringComparison.Ordinal));
        foreach (var zone in zones)
        {
            var project = new WinForgeProject { TimeZone = new TimeZoneSettings(ChoiceMode.Custom, zone.Id) };
            Assert.True(ProjectValidator.Validate(project).IsValid, zone.Id);
        }
    }
}
