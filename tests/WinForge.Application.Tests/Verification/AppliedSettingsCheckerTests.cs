using WinForge.Application.Drivers;
using WinForge.Application.Verification;
using WinForge.Core.Deployment;
using WinForge.Core.Drivers;

namespace WinForge.Application.Tests.Verification;

public sealed class AppliedSettingsCheckerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "wf-chk-" + Guid.NewGuid().ToString("N"));

    private sealed class FakeRegistry(Dictionary<string, object> values) : IRegistryReader
    {
        public object? Read(ExpectedHive hive, string key, string name) => values.GetValueOrDefault($"{hive}|{key}|{name}");
    }

    private static ExpectedValue Value(string id, string name, string kind, string value, ExpectedHive hive = ExpectedHive.Machine) =>
        new(id, hive, @"SOFTWARE\Teste", name, kind, value);

    [Fact]
    public void Check_TodosIguais_Aplicado()
    {
        var manifest = new ExpectedSettingsManifest(1, [Value("system.longPaths", "A", "dWord", "1"), Value("system.longPaths", "B", "text", "Off")]);
        var reader = new FakeRegistry(new() { [@"Machine|SOFTWARE\Teste|A"] = 1, [@"Machine|SOFTWARE\Teste|B"] = "off" });

        var check = Assert.Single(AppliedSettingsChecker.Check(manifest, reader));

        Assert.Equal(CheckStatus.Applied, check.Status);
        Assert.Equal("Caminhos longos ativados", check.Label);
        Assert.Empty(check.Problems);
    }

    [Fact]
    public void Check_UmAusenteUmDiferente_EmParteENaoAplicado()
    {
        var manifest = new ExpectedSettingsManifest(1,
        [
            Value("update.noAutoRestart", "AUOptions", "dWord", "4"),
            Value("update.noAutoRestart", "NoAutoRebootWithLoggedOnUsers", "dWord", "1"),
            Value("start.hideRecommended", "HideRecommendedSection", "dWord", "1"),
        ]);
        var reader = new FakeRegistry(new() { [@"Machine|SOFTWARE\Teste|AUOptions"] = 3, [@"Machine|SOFTWARE\Teste|NoAutoRebootWithLoggedOnUsers"] = 1 });

        var checks = AppliedSettingsChecker.Check(manifest, reader);

        var update = checks.Single(static c => c.SettingId == "update.noAutoRestart");
        Assert.Equal(CheckStatus.Partial, update.Status);
        Assert.Contains("3 (esperado 4)", Assert.Single(update.Problems), StringComparison.Ordinal);
        var start = checks.Single(static c => c.SettingId == "start.hideRecommended");
        Assert.Equal(CheckStatus.NotApplied, start.Status);
        Assert.Contains("ausente", start.Problems[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Check_UnreadableOnly_UnverifiableWithoutPending()
    {
        var manifest = new ExpectedSettingsManifest(1, [Value("security.smartScreenWindows", "Enabled", "dWord", "0")]);

        var check = Assert.Single(AppliedSettingsChecker.Check(manifest, new ThrowingRegistry()));

        Assert.Equal(CheckStatus.Unverifiable, check.Status);
        Assert.Empty(check.Pending!);
        Assert.Contains("protegido", check.Problems[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Check_MissingValues_ListedAsPendingToApply()
    {
        var manifest = new ExpectedSettingsManifest(1,
        [
            Value("update.noAutoRestart", "AUOptions", "dWord", "4"),
            Value("update.noAutoRestart", "NoAutoRebootWithLoggedOnUsers", "dWord", "1"),
        ]);
        var reader = new FakeRegistry(new() { [@"Machine|SOFTWARE\Teste|NoAutoRebootWithLoggedOnUsers"] = 1 });

        var check = Assert.Single(AppliedSettingsChecker.Check(manifest, reader));

        Assert.Equal(CheckStatus.Partial, check.Status);
        Assert.Equal("AUOptions", Assert.Single(check.Pending!).Name);
    }

    private sealed class ThrowingRegistry : IRegistryReader
    {
        public object? Read(ExpectedHive hive, string key, string name) => throw new UnauthorizedAccessException("negado");
    }

    [Theory]
    [InlineData("dWord", "4294967295", -1, true)]
    [InlineData("dWord", "0", 1, false)]
    [InlineData("expandText", @"%SystemRoot%\System32\shell32.dll,-50", @"%SystemRoot%\System32\shell32.dll,-50", true)]
    [InlineData("text", "", "", true)]
    public void Matches_Tipos(string kind, string expected, object actual, bool result)
    {
        Assert.Equal(result, AppliedSettingsChecker.Matches(Value("x", "n", kind, expected), actual));
    }

    [Fact]
    public async Task Read_ArquivoDaIso_LeHiveEmCamelCase()
    {
        Directory.CreateDirectory(_root);
        await File.WriteAllTextAsync(Path.Combine(_root, ExpectedSettingsManifest.FileName), """
            { "schemaVersion": 1, "values": [ { "settingId": "taskbar.left", "hive": "currentUser", "key": "Software\\X", "name": "TaskbarAl", "kind": "dWord", "value": "0" } ] }
            """);

        var manifest = await AppliedSettingsChecker.ReadAsync(_root, CancellationToken.None);

        Assert.Equal(ExpectedHive.CurrentUser, Assert.Single(manifest!.Values).Hive);
        Assert.Null(await AppliedSettingsChecker.ReadAsync(Path.Combine(_root, "nada"), CancellationToken.None));
    }

    [Fact]
    public async Task Coverage_IdDeHardwareNoInf_EstaNoBackup()
    {
        Directory.CreateDirectory(Path.Combine(_root, "oem12"));
        await File.WriteAllTextAsync(Path.Combine(_root, "oem12", "e1r.inf"), "%E15B8% = E15B8.ndi, pci\\ven_8086&dev_15b8");
        var text = await DriverCoverage.ReadInfTextAsync(_root, CancellationToken.None);

        Assert.True(DriverCoverage.Covers(text, new ProblemDevice("Ethernet", "Net", 28, [@"PCI\VEN_8086&DEV_15B8&SUBSYS_1", @"PCI\VEN_8086&DEV_15B8"])));
        Assert.False(DriverCoverage.Covers(text, new ProblemDevice("Outro", "", 28, [@"ACPI\VEN_ASUS&DEV_2001"])));
        Assert.False(DriverCoverage.Covers(text, new ProblemDevice("Sem ID", "", 28, [])));
    }

    [Fact]
    public void ProblemDevice_CodigosIgnoradosETexto()
    {
        Assert.False(ProblemDevice.IsRelevant(22));
        Assert.False(ProblemDevice.IsRelevant(45));
        Assert.True(ProblemDevice.IsRelevant(28));
        Assert.Equal("Sem driver", new ProblemDevice("x", "", 28, []).ProblemText);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }
}
