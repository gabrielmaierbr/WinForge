using WinForge.Core.Debloat;
using WinForge.Core.Features;
using WinForge.Core.Project;

namespace WinForge.Core.Tests.Debloat;

public class DebloatCatalogTests
{
    [Fact]
    public void All_Has59UniqueValidIds()
    {
        Assert.Equal(59, DebloatCatalog.All.Count);
        Assert.Equal(59, DebloatCatalog.All.Select(static i => i.Id).Distinct(StringComparer.Ordinal).Count());
        Assert.All(DebloatCatalog.All, static i => Assert.True(FeatureId.TryParse(i.Id, out _), i.Id));
    }

    [Fact]
    public void All_EveryItemHasAtLeastOneTarget()
    {
        Assert.All(DebloatCatalog.All, static i => Assert.NotEmpty(i.Targets));
    }

    [Fact]
    public void All_TargetsAreExactIdentifiersWithoutWildcards()
    {
        Assert.All(DebloatCatalog.All.SelectMany(static i => i.Targets), static t =>
        {
            Assert.DoesNotContain('*', t.Identifier);
            Assert.DoesNotContain('\'', t.Identifier);
            Assert.False(string.IsNullOrWhiteSpace(t.Identifier));
        });
    }

    [Theory]
    [InlineData("Visualizador 3D")]
    [InlineData("Calculadora")]
    [InlineData("Pessoas")]
    [InlineData("Reconhecimento facial (Windows Hello)")]
    [InlineData("Vincular ao Celular")]
    [InlineData("Windows Media Player (clássico)")]
    public void All_NomesEmPortugues(string label)
    {
        Assert.Contains(DebloatCatalog.All, i => i.Label == label);
    }

    [Theory]
    [InlineData("debloat.microsoftStore")]
    [InlineData("debloat.windowsTerminal")]
    [InlineData("debloat.mediaFeatures")]
    public void HighImpactItems_AreFlagged(string id)
    {
        Assert.True(DebloatCatalog.TryGet(id, out var item));
        Assert.True(item.HighImpact);
    }

    [Fact]
    public void BetaItems_MatchReference()
    {
        Assert.Equal(["debloat.gameAssist", "debloat.handwriting", "debloat.speech"],
            DebloatCatalog.All.Where(static i => i.Beta).Select(static i => i.Id));
    }

    [Fact]
    public void Resolve_ReturnsCatalogOrder()
    {
        var items = DebloatCatalog.Resolve(["debloat.yourPhone", "debloat.viewer3D"]);

        Assert.Equal(["debloat.viewer3D", "debloat.yourPhone"], items.Select(static i => i.Id));
    }

    [Fact]
    public void Validate_UnknownDebloatId_ReturnsError()
    {
        var project = new WinForgeProject { Debloat = new DebloatSettings(["debloat.naoExiste"]) };

        Assert.Contains(ProjectValidator.Validate(project).Issues, static i => i.Code == "debloat.unknownItem");
    }

    [Fact]
    public void NewProject_HasNothingSelected()
    {
        Assert.Empty(new WinForgeProject().Debloat.SelectedIds);
    }
}
