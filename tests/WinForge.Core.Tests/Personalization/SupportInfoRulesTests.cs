using WinForge.Core.Personalization;

namespace WinForge.Core.Tests.Personalization;

public sealed class SupportInfoRulesTests
{
    [Theory]
    [InlineData("loja.com.br", "https://loja.com.br/")]
    [InlineData("http://loja.com.br/contato", "http://loja.com.br/contato")]
    [InlineData("ftp://loja.com.br", null)]
    [InlineData("javascript:alert(1)", null)]
    [InlineData("loja", null)]
    [InlineData("", null)]
    public void NormalizeUrl_Formats(string url, string? expected) => Assert.Equal(expected, SupportInfoRules.NormalizeUrl(url));

    [Fact]
    public void Validate_Off_NoProblems() =>
        Assert.Empty(SupportInfoRules.Validate(new SupportInfoSettings { Apply = false, Url = "inválido" }));

    [Fact]
    public void Validate_OnWithoutData_AsksForData() =>
        Assert.Single(SupportInfoRules.Validate(new SupportInfoSettings { Apply = true }));

    [Fact]
    public void Validate_LineBreak_Rejected() =>
        Assert.Single(SupportInfoRules.Validate(new SupportInfoSettings { Apply = true, Manufacturer = "Loja\r\nX" }));

    [Fact]
    public void Validate_Complete_Ok() =>
        Assert.Empty(SupportInfoRules.Validate(new SupportInfoSettings { Apply = true, Manufacturer = "Loja", Phone = "(11) 4000-0000", Url = "loja.com.br" }));
}
