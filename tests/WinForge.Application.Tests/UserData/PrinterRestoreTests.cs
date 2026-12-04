using WinForge.Application.Network;
using WinForge.Application.UserData;
using WinForge.Core.UserData;

namespace WinForge.Application.Tests.UserData;

public sealed class PrinterRestoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "WinForgeTests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private sealed class FakePrinters(params string[] existing) : IPrinterRestorer
    {
        public List<string> Calls { get; } = [];

        public Task<IReadOnlyList<string>> PrinterNamesAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<string>>(existing);

        public Task<SystemChangeResult> AddDriverAsync(string driver, string? infPath, CancellationToken cancellationToken)
        {
            Calls.Add($"driver {driver} {(infPath is null ? "-" : Path.GetFileName(infPath))} {(infPath is not null && File.Exists(infPath))}");
            return Ok();
        }

        public Task<SystemChangeResult> AddIpAsync(string name, string address, string driver, CancellationToken cancellationToken)
        {
            Calls.Add($"ip {name} {address}");
            return Ok();
        }

        public Task<SystemChangeResult> AddSharedAsync(string connection, CancellationToken cancellationToken)
        {
            Calls.Add($"shared {connection}");
            return Ok();
        }

        public Task<SystemChangeResult> SetDefaultAsync(string name, CancellationToken cancellationToken)
        {
            Calls.Add($"default {name}");
            return Ok();
        }

        private static Task<SystemChangeResult> Ok() => Task.FromResult(new SystemChangeResult(true, 0, "ok"));
    }

    private (string Folder, UserDataManifest Manifest) Backup(params PrinterFound[] printers)
    {
        var sources = printers.Select(PrinterBackupRules.ToSource).OfType<UserDataSource>().ToList();
        var target = Path.Combine(_root, "backup");
        var manifest = UserDataBackupService.BackupAsync(sources, target, "PC", "Cliente", DateTime.UtcNow, null, CancellationToken.None).GetAwaiter().GetResult();
        return (target, manifest);
    }

    private string DriverPackage()
    {
        var folder = Path.Combine(_root, "Windows", "System32", "DriverStore", "FileRepository", "hpcu270u.inf_amd64_1");
        Directory.CreateDirectory(Path.Combine(folder, "amd64"));
        File.WriteAllText(Path.Combine(folder, "hpcu270u.inf"), "[Version]");
        File.WriteAllText(Path.Combine(folder, "amd64", "hpcu270u.dll"), "dll");
        return Path.Combine(folder, "hpcu270u.inf");
    }

    private static UserDataPaths NoPaths() => new(new Dictionary<string, string>(), "x", "y");

    [Fact]
    public async Task Restore_NetworkPrinter_CopiesPackageAddsDriverQueueAndDefault()
    {
        var (folder, manifest) = Backup(new PrinterFound("HP Escritório", "HP Universal", "IP_192.168.0.50", "192.168.0.50", false, true, DriverPackage()));
        Assert.Equal(2, manifest.Items[0].Files);
        var printers = new FakePrinters();

        var results = await UserDataRestoreService.RestoreAsync(folder, manifest, [manifest.Items[0].Id], NoPaths(), static _ => false, null, CancellationToken.None, printers);

        Assert.Equal("ok", results[0].Kind);
        Assert.Equal(["driver HP Universal hpcu270u.inf True", "ip HP Escritório 192.168.0.50", "default HP Escritório"], printers.Calls);
    }

    [Fact]
    public async Task Restore_SharedAndUsb_ReconnectsAndInstallsDriverOnly()
    {
        var (folder, manifest) = Backup(
            new PrinterFound(@"\\SERVIDOR\Financeiro", "Canon", "", null, true, false, null),
            new PrinterFound("Epson", "EPSON L3250", "USB001", null, false, false, DriverPackage()));
        var printers = new FakePrinters();

        var results = await UserDataRestoreService.RestoreAsync(folder, manifest, [.. manifest.Items.Select(static i => i.Id)], NoPaths(), static _ => false, null, CancellationToken.None, printers);

        Assert.All(results, static r => Assert.Equal("ok", r.Kind));
        Assert.Equal([@"shared \\SERVIDOR\Financeiro", "driver EPSON L3250 hpcu270u.inf True"], printers.Calls);
    }

    [Fact]
    public async Task Restore_ExistingName_LeavesItAlone()
    {
        var (folder, manifest) = Backup(new PrinterFound("HP", "HP Universal", "IP_10.0.0.5", "10.0.0.5", false, false, null));
        var printers = new FakePrinters("hp");

        var results = await UserDataRestoreService.RestoreAsync(folder, manifest, [manifest.Items[0].Id], NoPaths(), static _ => false, null, CancellationToken.None, printers);

        Assert.Equal("warn", results[0].Kind);
        Assert.Empty(printers.Calls);
    }

    [Fact]
    public async Task Restore_EditedManifest_RejectedBeforeAnyChange()
    {
        var (folder, manifest) = Backup(new PrinterFound("HP", "HP Universal", "IP_10.0.0.5", "10.0.0.5", false, false, DriverPackage()));
        var item = manifest.Items[0];
        var edited = manifest with { Items = [item with { Printer = item.Printer! with { InfFile = @"..\..\evil.inf" } }] };
        var printers = new FakePrinters();

        var results = await UserDataRestoreService.RestoreAsync(folder, edited, [item.Id], NoPaths(), static _ => false, null, CancellationToken.None, printers);

        Assert.Equal("error", results[0].Kind);
        Assert.Empty(printers.Calls);
    }

    [Fact]
    public async Task Backup_ManifestRoundTrip_KeepsPrinter()
    {
        var (folder, _) = Backup(new PrinterFound("HP", "HP Universal", "IP_10.0.0.5", "10.0.0.5", false, true, DriverPackage()));

        var found = await UserDataBackupService.FindAsync(folder, CancellationToken.None);

        Assert.Equal(new PrinterBackup("HP", "HP Universal", PrinterLink.Network, "10.0.0.5", true, "hpcu270u.inf"), found!.Value.Manifest.Items[0].Printer);
    }
}
