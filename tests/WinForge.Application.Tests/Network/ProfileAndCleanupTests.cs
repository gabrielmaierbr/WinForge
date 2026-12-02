using WinForge.Application.Deployment;
using WinForge.Application.Network;
using WinForge.Core.Applications;
using WinForge.Core.Deployment;
using WinForge.Core.Security;

namespace WinForge.Application.Tests.Network;

public sealed class ProfileAndCleanupTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "wf-prof-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void Sanitize_DescartaInvalidos_MantemValidos()
    {
        var profile = new SetupProfile(1, "Filial", ["192.168.0.10", "1.1"], "empresa", new ProfileProxy("proxy.local", 3128, null, true, false),
            new ProfilePower(PowerPlan.Balanced, 10, 5, 0, 15),
            [new ProfilePrinter("RH", "192.168.0.50", "Driver X"), new ProfilePrinter("", "x", "y")],
            [new ProfileDrive("z", @"\\srv\dados", true), new ProfileDrive("C", @"\\srv\x", true)]);

        var clean = SetupProfileJson.Sanitize(profile, out var ignored);

        Assert.Equal(["192.168.0.10"], clean.DnsServers);
        Assert.Null(clean.Domain);
        Assert.NotNull(clean.Proxy);
        Assert.Single(clean.Printers!);
        Assert.Equal("Z:", Assert.Single(clean.Drives!).Letter);
        Assert.Equal(4, ignored.Count);
    }

    [Fact]
    public async Task SalvarELer_IdaEVolta()
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "filial" + SetupProfile.Extension);
        var profile = new SetupProfile(1, "Filial", ["10.0.0.2"], "empresa.local", null, new ProfilePower(PowerPlan.HighPerformance, 0, 0, 0, 0), [], []);

        await SetupProfileJson.SaveAsync(profile, path, CancellationToken.None);
        var (read, ignored) = await SetupProfileJson.LoadAsync(path, CancellationToken.None);

        Assert.Empty(ignored);
        Assert.Equal("empresa.local", read.Domain);
        Assert.Equal(PowerPlan.HighPerformance, read.Power!.Plan);
        Assert.DoesNotContain("senha", await File.ReadAllTextAsync(path), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Cleanup_SoInstaladosComSucesso()
    {
        Directory.CreateDirectory(Path.Combine(_dir, "Installers", "ok"));
        Directory.CreateDirectory(Path.Combine(_dir, "Installers", "falhou"));
        File.WriteAllText(Path.Combine(_dir, "Installers", "ok", "a.msi"), "12345");
        File.WriteAllText(Path.Combine(_dir, "Installers", "falhou", "b.exe"), "x");
        var manifest = new PackagesManifest(1, Guid.NewGuid(), [Pkg("ok"), Pkg("falhou")]);
        var now = DateTime.UtcNow;
        var state = new DeploymentState(1, manifest.DeploymentId, "h",
            [new PackageRunState("ok", PackageStatus.Succeeded, 1, 0, null, now, now), new PackageRunState("falhou", PackageStatus.Failed, 1, 1603, null, now, now)],
            false, now, null);

        var plan = InstallerCleanup.Plan(manifest, state, _dir);
        var (freed, failed) = InstallerCleanup.Execute(plan);

        Assert.Equal("ok", Assert.Single(plan).PackageId);
        Assert.Equal(5, freed);
        Assert.Empty(failed);
        Assert.False(Directory.Exists(Path.Combine(_dir, "Installers", "ok")));
        Assert.True(Directory.Exists(Path.Combine(_dir, "Installers", "falhou")));
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private static ManifestPackage Pkg(string id) =>
        new(id, id, InstallerKind.Msi, InstallMode.Silent, $@"Installers\{id}\{id}.msi", [], 1, false, [], [0], [3010]);
}
