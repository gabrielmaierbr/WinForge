using WinForge.Application.Drivers;
using WinForge.Core.Drivers;

namespace WinForge.Application.Tests.Drivers;

public sealed class DriverRestoreOrderTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "wf-drvord-" + Guid.NewGuid().ToString("N"));

    private static DriverBackupPackage Package(string name, string className, params string[] devices) =>
        new(name, "Intel", className, "1.0", null, devices, Path.GetFileNameWithoutExtension(name), []);

    [Theory]
    [InlineData(0, DriverRestoreStatus.Installed)]
    [InlineData(3010, DriverRestoreStatus.RebootRequired)]
    [InlineData(259, DriverRestoreStatus.NotNeeded)]
    [InlineData(480, DriverRestoreStatus.Deferred)]
    [InlineData(482, DriverRestoreStatus.Deferred)]
    [InlineData(1, DriverRestoreStatus.Failed)]
    public void Classify_PnpTimeouts_Deferred(int code, DriverRestoreStatus expected) =>
        Assert.Equal(expected, DriverRestoreService.Classify(code));

    [Fact]
    public void InstallOrder_StorageControllers_GoLast()
    {
        var rst = Package("oem5.inf", "SCSIAdapter", "Intel RST VMD Controller");
        var optane = Package("oem6.inf", "System", "Intel(R) Optane(TM) Memory and Storage Management");
        var audio = Package("oem7.inf", "MEDIA", "Realtek High Definition Audio");
        var net = Package("oem8.inf", "Net", "Intel Ethernet");

        var order = DriverRestoreService.InstallOrder([rst, audio, optane, net]);

        Assert.Equal(["oem7.inf", "oem8.inf", "oem5.inf", "oem6.inf"], order.Select(static p => p.PublishedName));
    }

    [Fact]
    public void DisplayName_UsesDeviceThenProvider()
    {
        Assert.Equal("Realtek High Definition Audio", DriverRestoreService.DisplayName(Package("oem7.inf", "MEDIA", " Realtek High Definition Audio ")));
        Assert.Equal("Intel · MEDIA", DriverRestoreService.DisplayName(Package("oem7.inf", "MEDIA")));
    }

    [Fact]
    public async Task RestoreAsync_Timeout_RestDeferredWithoutCallingInstaller()
    {
        var packages = new[] { Package("oem1.inf", "Net", "Rede"), Package("oem2.inf", "MEDIA", "Som"), Package("oem3.inf", "Display", "Vídeo") };
        packages = [.. packages.Select(WithInf)];

        var manifest = new DriverBackupManifest(1, DateTime.UtcNow, "Demo", "Demo", "26100", "amd64", packages);
        var installer = new HangingInstaller(hangOnCall: 2);
        var started = new List<string>();

        var results = await DriverRestoreService.RestoreAsync(_root, manifest, installer, null, CancellationToken.None, p => started.Add(p.PublishedName));

        Assert.Equal([DriverRestoreStatus.Installed, DriverRestoreStatus.Deferred, DriverRestoreStatus.Deferred], results.Select(static r => r.Status));
        Assert.Equal(2, installer.Calls);
        Assert.Equal(["oem1.inf", "oem2.inf"], started);
        Assert.Equal("Vídeo", results[2].Name);
    }

    [Fact]
    public async Task RestoreAsync_Only_RetriesJustTheListed()
    {
        var packages = new[] { Package("oem1.inf", "Net", "Rede"), Package("oem2.inf", "MEDIA", "Som") };
        packages = [.. packages.Select(WithInf)];

        var manifest = new DriverBackupManifest(1, DateTime.UtcNow, "Demo", "Demo", "26100", "amd64", packages);

        var results = await DriverRestoreService.RestoreAsync(_root, manifest, new HangingInstaller(hangOnCall: 99), null, CancellationToken.None, only: ["OEM2.INF"]);

        Assert.Equal("oem2.inf", Assert.Single(results).PublishedName);
    }

    /// <summary>Grava um .inf de verdade com o SHA-256 no manifesto (pacote íntegro).</summary>
    private DriverBackupPackage WithInf(DriverBackupPackage package)
    {
        var relative = Path.Combine(package.Folder, "driver.inf");
        var full = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, package.PublishedName);
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(full)));
        return package with { Files = [new WinForge.Core.Deployment.ManifestFile(relative, hash)] };
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private sealed class HangingInstaller(int hangOnCall) : IDriverInstaller
    {
        public int Calls { get; private set; }

        public Task<(int ExitCode, string Output)> AddAsync(string packageFolder, CancellationToken cancellationToken)
        {
            Calls++;
            return Calls == hangOnCall ? throw new TimeoutException("pnputil passou de 5 min") : Task.FromResult((0, "ok"));
        }
    }
}
