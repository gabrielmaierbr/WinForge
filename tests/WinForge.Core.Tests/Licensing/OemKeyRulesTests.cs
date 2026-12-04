using WinForge.Core.Licensing;

namespace WinForge.Core.Tests.Licensing;

public sealed class OemKeyRulesTests
{
    // Chave genérica pública de instalação do Windows Pro (não ativa nada).
    private const string GenericProKey = "VK7JG-NPHTM-C97JM-9MPGT-3V66T";

    [Fact]
    public void From_ValidKey_KeepsOnlyLastCharactersAndEdition()
    {
        var info = OemKeyRules.From(GenericProKey, "[4.0] Professional OEM:DM");

        Assert.Equal(new OemKeyInfo("3V66T", "Professional"), info);
        Assert.DoesNotContain("VK7JG", info.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("nada")]
    public void From_NoKey_None(string? key) => Assert.False(OemKeyRules.From(key, "[4.0] Core OEM:DM").Present);

    [Theory]
    [InlineData("[4.0] CoreSingleLanguage OEM:DM", "CoreSingleLanguage")]
    [InlineData("[4.0] Core OEM:DM", "Core")]
    [InlineData("Professional", "Professional")]
    [InlineData("[4.0] Pro; rm OEM", null)]
    [InlineData("", null)]
    public void EditionIdFrom_Descriptions(string description, string? expected) => Assert.Equal(expected, OemKeyRules.EditionIdFrom(description));

    [Fact]
    public void Describe_ShowsEditionAndFinal() =>
        Assert.Equal("Windows Pro · final 3V66T", OemKeyRules.Describe(new OemKeyInfo("3V66T", "Professional")));

    [Fact]
    public void Mismatch_ProKeyOnHome_Warns()
    {
        var warning = OemKeyRules.Mismatch(new OemKeyInfo("3V66T", "Professional"), "Core");

        Assert.NotNull(warning);
        Assert.Contains("Windows Pro", warning, StringComparison.Ordinal);
        Assert.Contains("Windows Home", warning, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Professional", "professional")]
    [InlineData(null, "Core")]
    [InlineData("Core", null)]
    public void Mismatch_SameOrUnknown_NoWarning(string? keyEdition, string? installed) =>
        Assert.Null(OemKeyRules.Mismatch(new OemKeyInfo("3V66T", keyEdition), installed));

    [Fact]
    public void Advice_NoKey_MentionsDigitalLicenseAndInstalledEdition() =>
        Assert.Contains("Windows Home", OemKeyRules.Advice(OemKeyInfo.None, "Core"), StringComparison.Ordinal);
}
