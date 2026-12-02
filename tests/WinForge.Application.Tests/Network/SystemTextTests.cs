using WinForge.Application.Network;
using WinForge.Core.Network;

namespace WinForge.Application.Tests.Network;

public class SystemTextTests
{
    private const string Active = "GUID do Esquema de Energia: 8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c  (Alto desempenho)\r\n";

    private const string Query = """
        GUID do Esquema de Energia: 8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c  (Alto desempenho)
          GUID do Subgrupo: 7516b95f-f776-4464-8c53-06167f40cc99  (Vídeo)
            GUID da Configuração de Energia: 3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e  (Desligar vídeo após)
              Configuração Mínima Possível: 0x00000000
              Configuração Máxima Possível: 0xffffffff
              Incremento de Configurações Possíveis: 0x00000001
              Unidades de Configurações Possíveis: segundos
            Índice de Configurações de Correntes Alternadas Atuais: 0x0000012c
            Índice de Configurações de Correntes Contínuas Atuais: 0x00000258
        """;

    [Fact]
    public void ActiveScheme_LeGuidENome()
    {
        Assert.Equal("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c", PowerCfgText.ActiveScheme(Active));
        Assert.Equal("Alto desempenho", PowerCfgText.ActiveSchemeName(Active));
    }

    [Fact]
    public void Timeouts_UltimosValores_AcEDcEmMinutos() =>
        Assert.Equal((5, 10), PowerCfgText.Timeouts(Query));

    [Fact]
    public void Timeouts_SaidaVazia_Nulos() =>
        Assert.Equal((null, null), PowerCfgText.Timeouts(string.Empty));

    [Theory]
    [InlineData("proxy.empresa.local", "8080", "proxy.empresa.local:8080")]
    [InlineData("10.0.0.5", "3128", "10.0.0.5:3128")]
    public void Proxy_Valido_Servidor(string host, string port, string expected)
    {
        Assert.Empty(ProxyInput.Validate(host, port, out var server));
        Assert.Equal(expected, server);
    }

    [Theory]
    [InlineData("", "8080")]
    [InlineData("proxy empresa", "8080")]
    [InlineData("proxy.local", "0")]
    [InlineData("proxy.local", "70000")]
    [InlineData("proxy.local", "abc")]
    public void Proxy_Invalido_Erro(string host, string port) => Assert.NotEmpty(ProxyInput.Validate(host, port, out _));

    [Fact]
    public void BuildBypass_ListaELocal() =>
        Assert.Equal("*.empresa.local;10.*;<local>", ProxyInput.BuildBypass("*.empresa.local; 10.*", bypassLocal: true));
}
