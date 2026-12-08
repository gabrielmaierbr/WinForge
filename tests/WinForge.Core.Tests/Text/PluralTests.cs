using WinForge.Core.Localization;
using WinForge.Core.Text;

namespace WinForge.Core.Tests.Text;

public sealed class PluralTests
{
    [Theory]
    [InlineData(0, "Nenhuma atualização disponível")]
    [InlineData(1, "1 atualização disponível")]
    [InlineData(2, "2 atualizações disponíveis")]
    [InlineData(15, "15 atualizações disponíveis")]
    public void Count_Updates_SingularPluralOrNone(long count, string expected) =>
        Assert.Equal(expected, Plural.Count(count, "atualização disponível", "atualizações disponíveis", "Nenhuma atualização disponível"));

    [Fact]
    public void Count_ZeroWithoutNoneText_UsesPlural() =>
        Assert.Equal("0 etapas", Plural.Count(0, "etapa", "etapas"));

    [Theory]
    [InlineData("en.json")]
    [InlineData("es.json")]
    public void Localization_NoKeyOrValueWithPluralMarkers(string file)
    {
        using var stream = typeof(Translator).Assembly.GetManifestResourceStream(
            typeof(Translator).Assembly.GetManifestResourceNames().Single(n => n.EndsWith(file, StringComparison.Ordinal)))!;
        using var doc = System.Text.Json.JsonDocument.Parse(stream);
        string[] markers = ["(s)", "(es)", "(ns)", "(ões)", "(is)"];
        var offenders = doc.RootElement.EnumerateObject()
            .Where(p => markers.Any(m => p.Name.Contains(m, StringComparison.Ordinal) || p.Value.GetString()!.Contains(m, StringComparison.Ordinal)))
            .Select(static p => p.Name).ToList();
        Assert.Empty(offenders);
    }
}
