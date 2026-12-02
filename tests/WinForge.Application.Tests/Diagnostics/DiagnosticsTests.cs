using WinForge.Application.Diagnostics;
using WinForge.Core.Applications;
using WinForge.Core.Deployment;
using WinForge.Core.Diagnostics;

namespace WinForge.Application.Tests.Diagnostics;

public class DiagnosticsTests
{
    private static readonly DateTime Now = new(2026, 12, 1, 15, 30, 0, DateTimeKind.Utc);

    private const string SampleJson = """
        {
          "items": [
            { "id": "system.name", "status": "available", "value": "PC-01" },
            { "id": "hardware.memory", "status": "available", "value": "17045651456" },
            { "id": "security.tpm", "status": "accessDenied", "value": null },
            { "id": "network.mac", "status": "available", "value": "Ethernet|AA-BB-CC-DD-EE-FF" },
            { "id": "desconhecido", "status": "available", "value": "x" }
          ],
          "bitlocker": {
            "status": "available",
            "volumes": [
              { "mountPoint": "C:", "volumeType": "OperatingSystem", "volumeStatus": "EncryptionInProgress",
                "protectionStatus": "Off", "encryptionPercentage": 42, "encryptionMethod": "XtsAes128" }
            ],
            "preventDeviceEncryption": 1,
            "policyManaged": false
          }
        }
        """;

    [Fact]
    public void Parse_ItemDisponivel_FormataValor()
    {
        var snapshot = DiagnosticsParser.Parse(SampleJson, Now);
        Assert.Equal("15,9 GB", snapshot.Find("hardware.memory")!.Value);
        Assert.Equal(ProbeStatus.Available, snapshot.Find("system.name")!.Status);
    }

    [Fact]
    public void Parse_AcessoNegado_MantemEstadoSemValor()
    {
        var tpm = DiagnosticsParser.Parse(SampleJson, Now).Find("security.tpm")!;
        Assert.Equal(ProbeStatus.AccessDenied, tpm.Status);
        Assert.Null(tpm.Value);
    }

    [Fact]
    public void Parse_ItemAusente_ViraErroNuncaZero()
    {
        var cpu = DiagnosticsParser.Parse(SampleJson, Now).Find("hardware.cpu")!;
        Assert.Equal(ProbeStatus.Error, cpu.Status);
        Assert.Equal("Não coletado.", cpu.Value);
    }

    [Fact]
    public void Parse_IdDesconhecido_Ignorado()
    {
        var snapshot = DiagnosticsParser.Parse(SampleJson, Now);
        Assert.Null(snapshot.Find("desconhecido"));
        Assert.Equal(DiagnosticCatalog.Entries.Count, snapshot.Items.Count);
    }

    [Fact]
    public void Parse_BitLocker_LeVolumeEPreferencia()
    {
        var bl = DiagnosticsParser.Parse(SampleJson, Now).BitLocker;
        var volume = Assert.Single(bl.Volumes);
        Assert.Equal("C:", volume.MountPoint);
        Assert.Equal(42, volume.EncryptionPercentage);
        Assert.True(bl.AutomaticEncryptionPrevented);
        Assert.Equal("criptografando (42%)", BitLockerText.VolumeStatus(volume.VolumeStatus, volume.EncryptionPercentage));
    }

    [Fact]
    public void Parse_SemBitLocker_NaoColetado()
    {
        var bl = DiagnosticsParser.Parse("""{ "items": [] }""", Now).BitLocker;
        Assert.Equal(ProbeStatus.Error, bl.Status);
        Assert.Empty(bl.Volumes);
    }

    [Fact]
    public void Preference_SemValor_PadraoDoWindows()
    {
        var bl = new BitLockerSnapshot(ProbeStatus.Available, [], null, true, null);
        Assert.Equal("padrão do Windows (pode criptografar sozinho) · há política da organização", BitLockerText.Preference(bl));
    }

    [Fact]
    public void Failed_TodosItens_MesmoEstado()
    {
        var snapshot = DiagnosticsParser.Failed(ProbeStatus.Timeout, "Excedeu 90 s.", Now);
        Assert.All(snapshot.Items, static i => Assert.Equal(ProbeStatus.Timeout, i.Status));
        Assert.Equal(ProbeStatus.Timeout, snapshot.BitLocker.Status);
    }

    [Fact]
    public void Build_OcultarIdentificadores_EscondeMac()
    {
        var report = SetupReportBuilder.Build(null, null, DiagnosticsParser.Parse(SampleJson, Now), hideIdentifiers: true, Now, "0.1.0");
        Assert.Equal(SetupReport.HiddenValue, report.Diagnostics!.Find("network.mac")!.Value);
        Assert.Equal("PC-01", report.Diagnostics.Find("system.name")!.Value);
        Assert.DoesNotContain("AA-BB-CC-DD-EE-FF", SetupReportBuilder.ToMarkdown(report), StringComparison.Ordinal);
    }

    [Fact]
    public void Build_MostrarIdentificadores_MantemMac()
    {
        var report = SetupReportBuilder.Build(null, null, DiagnosticsParser.Parse(SampleJson, Now), hideIdentifiers: false, Now, "0.1.0");
        Assert.Contains("AA-BB-CC-DD-EE-FF", report.Diagnostics!.Find("network.mac")!.Value, StringComparison.Ordinal);
    }

    [Fact]
    public void Build_FilaComEstado_ResultadoPorAplicativoNaOrdem()
    {
        var manifest = new PackagesManifest(1, Guid.NewGuid(),
        [
            Package("b", "Beta", 2),
            Package("a", "Alfa", 1),
        ]);
        var state = new DeploymentState(1, manifest.DeploymentId, "h",
        [
            new PackageRunState("a", PackageStatus.Succeeded, 1, 0, null, Now, Now),
            new PackageRunState("b", PackageStatus.Failed, 2, 1603, "Erro fatal", Now, Now),
        ], RebootPending: true, Now, null);

        var report = SetupReportBuilder.Build(manifest, state, null, hideIdentifiers: true, Now, "0.1.0");

        Assert.Equal(["Alfa", "Beta"], report.Packages.Select(static p => p.Name));
        Assert.Equal(1603, report.Packages[1].ExitCode);
        Assert.True(report.QueueRebootPending);
        var markdown = SetupReportBuilder.ToMarkdown(report);
        Assert.Contains("| Beta | Falhou | 2 | 1603 | Erro fatal |", markdown, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WriteAsync_GravaJsonEMarkdown()
    {
        var folder = Path.Combine(Path.GetTempPath(), "wf-report-" + Guid.NewGuid().ToString("N"));
        try
        {
            var report = SetupReportBuilder.Build(null, null, null, hideIdentifiers: true, Now, "0.1.0");
            var (json, markdown) = await SetupReportBuilder.WriteAsync(report, folder, CancellationToken.None);
            Assert.EndsWith("relatorio-20261201-153000.json", json, StringComparison.Ordinal);
            Assert.Contains("\"reportVersion\": 1", await File.ReadAllTextAsync(json), StringComparison.Ordinal);
            Assert.StartsWith("# Relatório", await File.ReadAllTextAsync(markdown), StringComparison.Ordinal);
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    [Fact]
    public void Warnings_TudoCerto_NenhumAviso()
    {
        const string json = """
            { "items": [
              { "id": "reboot.pending", "status": "available", "value": "none" },
              { "id": "network.connectivity", "status": "available", "value": "Ethernet|Internet" },
              { "id": "licensing.activation", "status": "available", "value": "1|Windows" },
              { "id": "devices.problems", "status": "available", "value": "0" } ] }
            """;
        var state = new DeploymentState(1, Guid.Empty, "h", [new PackageRunState("a", PackageStatus.Succeeded, 1, 0, null, Now, Now)], false, Now, Now);
        Assert.Empty(PanelWarnings.Build(state, DiagnosticsParser.Parse(json, Now)));
    }

    [Fact]
    public void Warnings_FalhaReinicioSemInternetNaoAtivado_AvisaCada()
    {
        const string json = """
            { "items": [
              { "id": "reboot.pending", "status": "available", "value": "wu" },
              { "id": "network.connectivity", "status": "available", "value": "Ethernet|LocalNetwork" },
              { "id": "licensing.activation", "status": "available", "value": "5|Windows" },
              { "id": "devices.problems", "status": "available", "value": "1|PCI Device" } ] }
            """;
        var state = new DeploymentState(1, Guid.Empty, "h", [new PackageRunState("a", PackageStatus.Failed, 1, 1603, null, Now, Now)], true, Now, null);
        Assert.Equal(6, PanelWarnings.Build(state, DiagnosticsParser.Parse(json, Now)).Count);
    }

    [Fact]
    public void Warnings_ItemSemPermissao_NaoGeraAviso()
    {
        var snapshot = DiagnosticsParser.Failed(ProbeStatus.AccessDenied, "negado", Now);
        Assert.Empty(PanelWarnings.Build(null, snapshot));
    }

    private static ManifestPackage Package(string id, string name, int order) =>
        new(id, name, InstallerKind.Msi, InstallMode.Silent, $@"Installers\{id}\{id}.msi", [], order, false, [], [0], [3010]);
}
