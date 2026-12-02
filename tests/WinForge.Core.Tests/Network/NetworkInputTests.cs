using WinForge.Core.Network;

namespace WinForge.Core.Tests.Network;

public class NetworkInputTests
{
    [Theory]
    [InlineData("192.168.0.10", true)]
    [InlineData("8.8.8.8", true)]
    [InlineData("10.0.0.1", true)]
    [InlineData("256.1.1.1", false)]
    [InlineData("192.168.01.1", false)]
    [InlineData("192.168.1", false)]
    [InlineData("0.0.0.0", false)]
    [InlineData("255.255.255.255", false)]
    [InlineData("abc", false)]
    [InlineData("", false)]
    public void IsValidAddress_Casos(string text, bool expected) => Assert.Equal(expected, Ipv4Text.IsValidAddress(text));

    [Theory]
    [InlineData(24, "255.255.255.0")]
    [InlineData(16, "255.255.0.0")]
    [InlineData(26, "255.255.255.192")]
    [InlineData(32, "255.255.255.255")]
    [InlineData(0, "0.0.0.0")]
    public void MaskFromPrefix_Valores(int prefix, string mask) => Assert.Equal(mask, Ipv4Text.MaskFromPrefix(prefix));

    [Fact]
    public void Dns_PrimarioESecundario_Validos()
    {
        var errors = DnsInput.Validate("192.168.0.10", "1.1.1.1", out var servers);
        Assert.Empty(errors);
        Assert.Equal(["192.168.0.10", "1.1.1.1"], servers);
    }

    [Fact]
    public void Dns_SemPrimario_Erro() =>
        Assert.Single(DnsInput.Validate("", "1.1.1.1", out _));

    [Fact]
    public void Dns_SecundarioInvalido_Erro() =>
        Assert.Single(DnsInput.Validate("192.168.0.10", "1.1", out _));

    [Fact]
    public void Dns_SecundarioRepetido_UmSo()
    {
        DnsInput.Validate("192.168.0.10", "192.168.0.10", out var servers);
        Assert.Single(servers);
    }

    [Theory]
    [InlineData("dominio.local", true)]
    [InlineData("corp.empresa.com.br", true)]
    [InlineData("dominio", false)]
    [InlineData("-dominio.local", false)]
    [InlineData("dominio..local", false)]
    [InlineData("", false)]
    public void ValidateDomain_Casos(string domain, bool valid) => Assert.Equal(valid, DomainInput.ValidateDomain(domain) is null);

    [Theory]
    [InlineData("joao", "empresa.local", @"EMPRESA\joao")]
    [InlineData(@"EMPRESA\joao", "empresa.local", @"EMPRESA\joao")]
    [InlineData("joao@empresa.local", "empresa.local", "joao@empresa.local")]
    public void NormalizeAccount_Formatos(string account, string domain, string expected) =>
        Assert.Equal(expected, DomainInput.NormalizeAccount(account, domain));
}

public class Ipv4InputTests
{
    [Theory]
    [InlineData("255.255.255.0", 24)]
    [InlineData("255.255.0.0", 16)]
    [InlineData("255.255.255.252", 30)]
    [InlineData("255.0.255.0", null)]
    [InlineData("255.255.255", null)]
    [InlineData("0.0.0.0", null)]
    public void PrefixFromMask_Casos(string mask, int? prefix) => Assert.Equal(prefix, Ipv4Input.PrefixFromMask(mask));

    [Fact]
    public void Validate_ConfiguracaoValida_MontaIp()
    {
        Assert.Empty(Ipv4Input.Validate("192.168.0.50", "255.255.255.0", "192.168.0.1", out var config));
        Assert.Equal(new Ipv4Static("192.168.0.50", 24, "192.168.0.1"), config);
    }

    [Fact]
    public void Validate_SemGateway_Aceita()
    {
        Assert.Empty(Ipv4Input.Validate("10.0.0.5", "255.0.0.0", "", out var config));
        Assert.Null(config!.Gateway);
    }

    [Theory]
    [InlineData("192.168.0.0", "255.255.255.0", "192.168.0.1")]
    [InlineData("192.168.0.255", "255.255.255.0", "192.168.0.1")]
    [InlineData("192.168.0.50", "255.255.255.0", "192.168.1.1")]
    [InlineData("192.168.0.50", "255.255.255.0", "192.168.0.50")]
    [InlineData("192.168.0.50", "255.0.255.0", "192.168.0.1")]
    [InlineData("192.168.0", "255.255.255.0", "192.168.0.1")]
    public void Validate_Invalidos_Erro(string ip, string mask, string gateway) =>
        Assert.NotEmpty(Ipv4Input.Validate(ip, mask, gateway, out _));
}

public class ShareInputTests
{
    [Theory]
    [InlineData(@"\\servidor\publico", true)]
    [InlineData(@"\\10.0.0.5\dados\financeiro", true)]
    [InlineData(@"\\servidor", false)]
    [InlineData(@"\servidor\publico", false)]
    [InlineData(@"C:\pasta", false)]
    [InlineData("", false)]
    public void ValidateUnc_Casos(string path, bool valid) => Assert.Equal(valid, ShareInput.ValidateUnc(path, "rede") is null);

    [Fact]
    public void ValidateLetter_EmUso_Erro() => Assert.NotNull(ShareInput.ValidateLetter("Z", ["C:", "Z:"]));

    [Fact]
    public void ValidateLetter_C_Erro() => Assert.NotNull(ShareInput.ValidateLetter("C", []));

    [Fact]
    public void ValidateLetter_Livre_Ok() => Assert.Null(ShareInput.ValidateLetter("Z:", ["C:"]));

    [Theory]
    [InlineData("192.168.0.50", true)]
    [InlineData("impressora-rh", true)]
    [InlineData("impressora rh", false)]
    public void ValidatePrinterAddress_Casos(string address, bool valid) => Assert.Equal(valid, ShareInput.ValidatePrinterAddress(address) is null);

    [Theory]
    [InlineData("RH - Laser", true)]
    [InlineData(@"RH\Laser", false)]
    [InlineData("", false)]
    public void ValidatePrinterName_Casos(string name, bool valid) => Assert.Equal(valid, ShareInput.ValidatePrinterName(name) is null);
}
