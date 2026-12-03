using WinForge.Core.Catalogs;
using WinForge.Core.Images;
using WinForge.Core.Personalization;

namespace WinForge.Core.Tests.Catalogs;

public class EditionAndRegionTests
{
    [Theory]
    [InlineData("Core", "YTMG3-N6DKC-DKB77-7M9GH-8HVX7")]
    [InlineData("Professional", "VK7JG-NPHTM-C97JM-9MPGT-3V66T")]
    [InlineData("professionalworkstation", "DXG7C-N36C4-C4HTG-X4T3X-2YV77")]
    public void GenericKeyFor_EdicaoConhecida_Chave(string edition, string key)
    {
        Assert.Equal(key, WindowsEditionKeys.GenericKeyFor(edition));
    }

    [Fact]
    public void GenericKeyFor_EdicaoDesconhecida_Nulo()
    {
        Assert.Null(WindowsEditionKeys.GenericKeyFor("ServerStandard"));
        Assert.Null(WindowsEditionKeys.GenericKeyFor(null));
    }

    [Theory]
    [InlineData("Core", true)]
    [InlineData("CoreSingleLanguage", true)]
    [InlineData("Professional", false)]
    [InlineData(null, false)]
    public void IsHome_Edicao_Resultado(string? edition, bool home)
    {
        Assert.Equal(home, WindowsEditionKeys.IsHome(edition));
    }

    [Theory]
    [InlineData(" abcde-fghij-klmno-pqrst-uvwxy ", "ABCDE-FGHIJ-KLMNO-PQRST-UVWXY")]
    [InlineData("ABCDEFGHIJKLMNOPQRSTUVWXY", null)]
    [InlineData("ABCDE-FGHIJ-KLMNO-PQRST", null)]
    [InlineData("", null)]
    public void NormalizeProductKey_Entrada_Resultado(string input, string? expected)
    {
        Assert.Equal(expected, WindowsEditionKeys.NormalizeProductKey(input));
    }

    [Fact]
    public void RegionCatalog_BrasilEPortugal_GeoIds()
    {
        Assert.Contains(RegionCatalog.All, static r => r.Id == "32" && r.DisplayName == "Brasil");
        Assert.Equal("32", RegionCatalog.ForLanguage("pt-BR"));
        Assert.Equal("193", RegionCatalog.ForLanguage("pt-PT"));
        Assert.Equal(RegionCatalog.All.Count, RegionCatalog.All.Select(static r => r.Id).Distinct().Count());
    }

    [Fact]
    public void VisiblePlaces_DuasPastas_ConcatenaGuidsNaOrdemDoIniciar()
    {
        var bytes = Convert.FromBase64String(VisualEffectCatalog.VisiblePlaces(StartFolder.Settings | StartFolder.Documents));

        Assert.Equal(32, bytes.Length);
        Assert.Equal(Convert.FromBase64String("ztU0LVr6Q0WC8iLm6vd3PA=="), bytes[..16]);
        Assert.Equal(Convert.FromBase64String("hghzUqpRQ0Kfeyd2WEZZ1A=="), bytes[16..]);
    }

    [Fact]
    public void VisualEffectCatalog_TodosOs17Efeitos()
    {
        Assert.Equal(17, VisualEffectCatalog.Effects.Count);
        Assert.Equal(9, VisualEffectCatalog.Folders.Count);
    }
}
