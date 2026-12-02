using WinForge.Core.Diagnostics;

namespace WinForge.Core.Tests.Diagnostics;

public class DiagnosticCatalogTests
{
    private static string Format(string id, string raw) => DiagnosticCatalog.FormatValue(DiagnosticCatalog.Find(id)!, raw);

    [Fact]
    public void Entries_IdsUnicos_SemRepeticao()
    {
        var ids = DiagnosticCatalog.Entries.Select(static e => e.Id).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Fact]
    public void Entries_SomenteMacEIdentificador()
    {
        var identifiers = DiagnosticCatalog.Entries.Where(static e => e.IsIdentifier).Select(static e => e.Id);
        Assert.Equal(["network.mac"], identifiers);
    }

    [Theory]
    [InlineData(512L, "512 B")]
    [InlineData(17_045_651_456L, "15,9 GB")]
    [InlineData(1_000_204_886_016L, "931,5 GB")]
    public void FormatBytes_Valores_FormatoBrasileiro(long bytes, string expected) =>
        Assert.Equal(expected, DiagnosticCatalog.FormatBytes(bytes));

    [Fact]
    public void FormatValue_Dominio_MostraDominio() =>
        Assert.Equal("Domínio corp.local", Format("system.membership", "domain|corp.local"));

    [Fact]
    public void FormatValue_GrupoDeTrabalho_MostraGrupo() =>
        Assert.Equal("Grupo de trabalho WORKGROUP", Format("system.membership", "workgroup|WORKGROUP"));

    [Theory]
    [InlineData("5", "5 min")]
    [InlineData("125", "2 h 5 min")]
    [InlineData("1500", "1 d 1 h 0 min")]
    public void FormatValue_TempoLigado_Legivel(string minutes, string expected) =>
        Assert.Equal(expected, Format("system.uptime", minutes));

    [Fact]
    public void FormatValue_TpmPresenteNaoPronto_NaoDizPronto() =>
        Assert.Equal("Presente 2.0 · não está pronto", Format("security.tpm", "True|False|2.0"));

    [Fact]
    public void FormatValue_SemTpm_NaoEncontrado() =>
        Assert.Equal("Não encontrado", Format("security.tpm", "False|False|"));

    [Fact]
    public void FormatValue_SecureBootBios_DistingueDeDesativado()
    {
        Assert.Equal("Não suportada (BIOS legado)", Format("security.secureboot", "bios"));
        Assert.Equal("Suportada, mas desativada", Format("security.secureboot", "off"));
    }

    [Fact]
    public void FormatValue_DiscoSemTipo_NaoPresumeSsd()
    {
        var text = Format("storage.disks", "Disco X|Unspecified|NVMe|512110190592");
        Assert.Equal("Disco X · 476,9 GB · NVMe", text);
    }

    [Fact]
    public void FormatValue_VariosVolumes_UmaLinhaPorVolume()
    {
        var text = Format("storage.volumes", "C|107374182400|512110190592;D|1073741824|2147483648");
        Assert.Equal($"C: 100,0 GB livres de 476,9 GB{Environment.NewLine}D: 1,0 GB livres de 2,0 GB", text);
    }

    [Fact]
    public void FormatValue_Ipv4Completo_MostraGatewayEDns() =>
        Assert.Equal($"Ethernet: 192.168.0.10/24{Environment.NewLine}Gateway: 192.168.0.1{Environment.NewLine}DNS: 192.168.0.2, 1.1.1.1",
            Format("network.ipv4", "Ethernet|192.168.0.10/24|192.168.0.1|192.168.0.2,1.1.1.1"));

    [Fact]
    public void FormatValue_AtivacaoLicenciada_NaoMostraChave() =>
        Assert.Equal("Ativado · Windows(R), Professional edition", Format("licensing.activation", "1|Windows(R), Professional edition"));

    [Fact]
    public void FormatValue_DispositivosComProblema_ContaENomes() =>
        Assert.Equal($"2 dispositivos{Environment.NewLine}PCI Device{Environment.NewLine}SM Bus Controller",
            Format("devices.problems", "2|PCI Device|SM Bus Controller"));

    [Fact]
    public void FormatValue_ReinicioPendente_ListaMotivos()
    {
        Assert.Equal("Não", Format("reboot.pending", "none"));
        Assert.Equal("Sim · Windows Update, arquivos aguardando substituição", Format("reboot.pending", "wu,pfro"));
    }

    [Fact]
    public void FormatValue_FormatoInesperado_DevolveTextoOriginal() =>
        Assert.Equal("abc", Format("hardware.memory", "abc"));
}
