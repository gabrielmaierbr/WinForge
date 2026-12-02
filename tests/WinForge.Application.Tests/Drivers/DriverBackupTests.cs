using WinForge.Application.Drivers;
using WinForge.Core.Drivers;

namespace WinForge.Application.Tests.Drivers;

public sealed class DriverBackupTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 12, 1, 18, 0, 0, DateTimeKind.Utc);
    private readonly string _root = Path.Combine(Path.GetTempPath(), "wf-drv-" + Guid.NewGuid().ToString("N"));

    private static readonly DriverInventory Inventory = new("ASRock", "X570 Phantom Gaming 4", "26300", "64 bits",
    [
        new DriverInfo("oem12.inf", "Intel", "Net", "12.19.2.45", "2024-01-10", ["Intel(R) I211 Gigabit"]),
        new DriverInfo("oem40.inf", "AMD", "System", "5.0.1", null, ["AMD GPIO"]),
        new DriverInfo("oem77.inf", "Realtek", "Media", "6.0.9", null, ["Realtek Audio"]),
    ]);

    public DriverBackupTests()
    {
        Write(@"oem12\e1r.inf", "inf");
        Write(@"oem12\e1r.sys", "sys");
        Write(@"oem40\amdgpio.inf", "inf2");
    }

    [Fact]
    public async Task WriteManifest_SoExportados_ComHashPorArquivo()
    {
        var manifest = await DriverBackupFiles.WriteManifestAsync(_root, Inventory, ["oem12.inf", "oem40.inf", "oem77.inf"], Now, CancellationToken.None);

        // oem77 não tem pasta (exportação falhou): fica fora do backup.
        Assert.Equal(["oem12.inf", "oem40.inf"], manifest.Packages.Select(static p => p.PublishedName));
        Assert.Equal(2, manifest.Packages[0].Files.Count);
        Assert.All(manifest.Packages.SelectMany(static p => p.Files), static f => Assert.Matches("^[0-9A-F]{64}$", f.Sha256!));
        Assert.True(File.Exists(Path.Combine(_root, DriverBackupManifest.FileName)));
    }

    [Fact]
    public async Task Verify_BackupIntegro_SemProblemas()
    {
        await DriverBackupFiles.WriteManifestAsync(_root, Inventory, ["oem12.inf", "oem40.inf"], Now, CancellationToken.None);

        var check = await DriverBackupFiles.VerifyAsync(_root, CancellationToken.None);

        Assert.True(check.IsValid);
        Assert.Equal("X570 Phantom Gaming 4", check.Manifest.Model);
        Assert.Equal(10, check.TotalBytes);
    }

    [Fact]
    public async Task Verify_ArquivoAlterado_Problema()
    {
        await DriverBackupFiles.WriteManifestAsync(_root, Inventory, ["oem12.inf"], Now, CancellationToken.None);
        Write(@"oem12\e1r.sys", "outro");

        var check = await DriverBackupFiles.VerifyAsync(_root, CancellationToken.None);

        Assert.False(check.IsValid);
        Assert.Contains(check.Problems, static p => p.Contains("alterado", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Verify_PastaSemManifesto_Recusa() =>
        await Assert.ThrowsAsync<InvalidDataException>(() => DriverBackupFiles.VerifyAsync(_root, CancellationToken.None));

    [Fact]
    public async Task Restore_PacoteAlterado_NaoInstala()
    {
        var manifest = await DriverBackupFiles.WriteManifestAsync(_root, Inventory, ["oem12.inf", "oem40.inf"], Now, CancellationToken.None);
        Write(@"oem40\amdgpio.inf", "trocado");
        var installer = new FakeInstaller(0);

        var results = await DriverRestoreService.RestoreAsync(_root, manifest, installer, null, CancellationToken.None);

        Assert.Equal(DriverRestoreStatus.Installed, results[0].Status);
        Assert.Equal(DriverRestoreStatus.Tampered, results[1].Status);
        Assert.Equal([Path.Combine(_root, "oem12")], installer.Calls);
    }

    [Theory]
    [InlineData(0, DriverRestoreStatus.Installed)]
    [InlineData(3010, DriverRestoreStatus.RebootRequired)]
    [InlineData(259, DriverRestoreStatus.NotNeeded)]
    [InlineData(1, DriverRestoreStatus.Failed)]
    public void Classify_CodigosDoPnputil(int code, DriverRestoreStatus expected) =>
        Assert.Equal(expected, DriverRestoreService.Classify(code));

    [Fact]
    public void Inside_CaminhoForaDaRaiz_Nulo() =>
        Assert.Null(DriverBackupFiles.Inside(_root, @"..\fora\x.inf"));

    [Fact]
    public void SuggestFolderName_ModeloComEspacos_SemCaracteresInvalidos() =>
        Assert.Equal("Drivers-X570-Phantom-Gaming-4-20261201-1800", DriverBackupFiles.SuggestFolderName("X570 Phantom Gaming 4", Now));

    [Theory]
    [InlineData("ASRock", "X570 Phantom Gaming 4", true)]
    [InlineData("asrock ", "x570  phantom gaming 4", true)]
    [InlineData("Dell Inc.", "Latitude 5440", false)]
    public void SameComputer_ComparaFabricanteEModelo(string manufacturer, string model, bool expected)
    {
        var manifest = new DriverBackupManifest(1, Now, "ASRock", "X570 Phantom Gaming 4", "26300", "64 bits", []);
        Assert.Equal(expected, DriverModelMatch.SameComputer(manifest, manufacturer, model));
    }

    [Theory]
    [InlineData("To Be Filled By O.E.M.", "X570 Phantom Gaming 4", "X570 Phantom Gaming 4")]
    [InlineData("Dell Inc.", "Latitude 5440", "Dell Inc. Latitude 5440")]
    public void DisplayName_FabricanteGenerico_Omitido(string manufacturer, string model, string expected) =>
        Assert.Equal(expected, DriverModelMatch.DisplayName(manufacturer, model));

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private void Write(string relative, string content)
    {
        var path = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    private sealed class FakeInstaller(int code) : IDriverInstaller
    {
        public List<string> Calls { get; } = [];

        public Task<(int ExitCode, string Output)> AddAsync(string packageFolder, CancellationToken cancellationToken)
        {
            Calls.Add(packageFolder);
            return Task.FromResult((code, "ok"));
        }
    }
}
