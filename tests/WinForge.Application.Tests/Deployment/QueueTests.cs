using WinForge.Application.Deployment;
using WinForge.Core.Applications;
using WinForge.Core.Contracts;
using WinForge.Core.Deployment;

namespace WinForge.Application.Tests.Deployment;

public sealed class QueueTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "WinForgeTests", Guid.NewGuid().ToString("N"));

    private sealed class MemoryStore : IDeploymentStateStore
    {
        public DeploymentState? State { get; set; }

        public List<PackageStatus[]> Snapshots { get; } = [];

        public Task<DeploymentState?> LoadAsync(CancellationToken cancellationToken) => Task.FromResult(State);

        public Task SaveAsync(DeploymentState state, CancellationToken cancellationToken)
        {
            State = state;
            Snapshots.Add([.. state.Packages.Select(static p => p.Status)]);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeExecutor(MemoryStore store, Dictionary<string, Queue<int>> codes) : IPackageExecutor
    {
        public List<string> Executed { get; } = [];

        public Task<PackageExecutionResult> ExecuteAsync(ManifestPackage package, string deploymentRoot, CancellationToken cancellationToken)
        {
            // O estado precisa estar salvo como Running antes de o instalador começar.
            Assert.Equal(PackageStatus.Running, store.State!.Packages.First(p => p.Id == package.Id).Status);
            Executed.Add(package.Id);
            var code = codes.TryGetValue(package.Id, out var q) && q.Count > 0 ? q.Dequeue() : 0;
            return Task.FromResult(new PackageExecutionResult(code, TimeSpan.FromSeconds(1), null));
        }
    }

    private static InstallerPackage Pkg(string id, InstallerKind kind = InstallerKind.Exe, bool network = false) =>
        new(id, id, PackageSource.LocalFolder, kind, $@"C:\i\{id}.{(kind == InstallerKind.Msi ? "msi" : "exe")}", null, 1, InstallMode.Interactive, [], RequiresNetwork: network);

    private static PackagesManifest Manifest(params InstallerPackage[] packages) =>
        PackagesManifestBuilder.Build(new ApplicationsSettings(null, packages), Guid.Parse("11111111-1111-1111-1111-111111111111"));

    [Fact]
    public void Builder_OnlyIncluded_OfflineFirst_RelativePaths()
    {
        var office = new InstallerPackage("office", "Office", PackageSource.LocalFolder, InstallerKind.Exe, @"D:\i\Office\setup.exe", @"D:\i\Office", 9, InstallMode.Custom, ["/configure", "config.xml"]);

        var manifest = Manifest(Pkg("web", network: true), Pkg("fora") with { Include = false }, Pkg("chrome", InstallerKind.Msi), office);

        Assert.Equal(["chrome", "office", "web"], manifest.Packages.Select(static p => p.Id));
        Assert.Equal(@"Installers\office\setup.exe", manifest.Packages[1].RelativePath);
        Assert.Equal([3010, 1641], manifest.Packages[0].RebootExitCodes);
        Assert.Empty(manifest.Packages[1].RebootExitCodes);
    }

    [Fact]
    public void Builder_MsixAndRunAsUser_CarriedToManifest()
    {
        var dx = Pkg("dx", InstallerKind.Msix) with { MainFile = @"C:\i\dx.appx", Mode = InstallMode.Silent };
        var spotify = Pkg("spotify") with { RunAsUser = true };

        var manifest = Manifest(dx, spotify);
        var back = DeploymentJson.ReadManifest(DeploymentJson.Serialize(manifest));

        Assert.Equal(InstallerKind.Msix, back.Packages[0].Type);
        Assert.Equal([3010], back.Packages[0].RebootExitCodes);
        Assert.False(back.Packages[0].RunAsUser);
        Assert.True(back.Packages[1].RunAsUser);
    }

    [Fact]
    public void Json_RoundTripsManifest()
    {
        var manifest = Manifest(Pkg("a"), Pkg("b", InstallerKind.Msi));

        var json = DeploymentJson.Serialize(manifest);
        var back = DeploymentJson.ReadManifest(json);

        Assert.Contains("\"type\": \"msi\"", json, StringComparison.Ordinal);
        Assert.Equal(manifest.Packages.Select(static p => p.Id), back.Packages.Select(static p => p.Id));
    }

    [Fact]
    public async Task Run_AllSucceed_SavesRunningBeforeEachAndFinishes()
    {
        var store = new MemoryStore();
        var exec = new FakeExecutor(store, []);
        var q = await InstallationQueueService.OpenAsync(Manifest(Pkg("a"), Pkg("b")), "h", exec, store, @"C:\d", CancellationToken.None);

        await q.RunAsync(CancellationToken.None);

        Assert.Equal(["a", "b"], exec.Executed);
        Assert.True(q.IsFinished);
        Assert.NotNull(q.State.CompletedUtc);
    }

    [Fact]
    public async Task Run_Msi3010_IsRebootPendingNotFailure()
    {
        var store = new MemoryStore();
        var exec = new FakeExecutor(store, new() { ["m"] = new([3010]) });
        var q = await InstallationQueueService.OpenAsync(Manifest(Pkg("m", InstallerKind.Msi), Pkg("b")), "h", exec, store, @"C:\d", CancellationToken.None);

        await q.RunAsync(CancellationToken.None);

        Assert.Equal(PackageStatus.RebootPending, q.State.Packages[0].Status);
        Assert.True(q.State.RebootPending);
        Assert.Equal(["m", "b"], exec.Executed);
    }

    [Fact]
    public async Task Run_Failure_StopsQueue_ThenRetryAndSkip()
    {
        var store = new MemoryStore();
        var exec = new FakeExecutor(store, new() { ["a"] = new([1603, 0]) });
        var q = await InstallationQueueService.OpenAsync(Manifest(Pkg("a"), Pkg("b")), "h", exec, store, @"C:\d", CancellationToken.None);

        await q.RunAsync(CancellationToken.None);
        Assert.Equal(PackageStatus.Failed, q.State.Packages[0].Status);
        Assert.Equal(PackageStatus.Pending, q.State.Packages[1].Status);
        Assert.True(q.HasAttention);

        await q.RetryAsync("a", CancellationToken.None);
        await q.RunAsync(CancellationToken.None);

        Assert.Equal(2, q.State.Packages[0].Attempts);
        Assert.True(q.IsFinished);
    }

    [Fact]
    public async Task Open_WithRunningState_BecomesUnknownAndIsNotReinstalled()
    {
        var store = new MemoryStore();
        var manifest = Manifest(Pkg("a"), Pkg("b"));
        var first = await InstallationQueueService.OpenAsync(manifest, "h", new FakeExecutor(store, []), store, @"C:\d", CancellationToken.None);
        store.State = first.State with { Packages = [first.State.Packages[0] with { Status = PackageStatus.Running, Attempts = 1 }, first.State.Packages[1]] };

        var exec = new FakeExecutor(store, []);
        var resumed = await InstallationQueueService.OpenAsync(manifest, "h", exec, store, @"C:\d", CancellationToken.None);
        await resumed.RunAsync(CancellationToken.None);

        Assert.Equal(PackageStatus.Unknown, resumed.State.Packages[0].Status);
        Assert.Empty(exec.Executed);

        await resumed.ConfirmInstalledAsync("a", CancellationToken.None);
        await resumed.RunAsync(CancellationToken.None);
        Assert.Equal(["b"], exec.Executed);
    }

    [Fact]
    public async Task Open_StateFromOtherManifest_Throws()
    {
        var store = new MemoryStore();
        await InstallationQueueService.OpenAsync(Manifest(Pkg("a")), "h1", new FakeExecutor(store, []), store, @"C:\d", CancellationToken.None);

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            InstallationQueueService.OpenAsync(Manifest(Pkg("a")), "h2", new FakeExecutor(store, []), store, @"C:\d", CancellationToken.None));
    }

    [Fact]
    public async Task CancelRemaining_SkipsPending()
    {
        var store = new MemoryStore();
        var q = await InstallationQueueService.OpenAsync(Manifest(Pkg("a"), Pkg("b")), "h", new FakeExecutor(store, []), store, @"C:\d", CancellationToken.None);

        await q.CancelRemainingAsync(CancellationToken.None);

        Assert.All(q.State.Packages, static p => Assert.Equal(PackageStatus.Skipped, p.Status));
    }

    [Fact]
    public async Task AtomicStore_SaveLoad_RoundTripsAndKeepsBackup()
    {
        var store = new AtomicDeploymentStateStore(Path.Combine(_dir, "State", "state.json"));
        var state = new DeploymentState(1, Guid.NewGuid(), "h", [PackageRunState.New("a")], false, DateTime.UtcNow, null);

        await store.SaveAsync(state, CancellationToken.None);
        await store.SaveAsync(state with { RebootPending = true }, CancellationToken.None);
        var loaded = await store.LoadAsync(CancellationToken.None);

        Assert.True(loaded!.RebootPending);
        Assert.True(File.Exists(store.Path + ".bak"));
        Assert.Equal(2, Directory.GetFiles(Path.Combine(_dir, "State")).Length);
    }

    [Fact]
    public async Task AtomicStore_CorruptFile_Throws()
    {
        var path = Path.Combine(_dir, "state.json");
        Directory.CreateDirectory(_dir);
        await File.WriteAllTextAsync(path, "{ quebrado");

        await Assert.ThrowsAsync<InvalidDataException>(() => new AtomicDeploymentStateStore(path).LoadAsync(CancellationToken.None));
    }

    [Fact]
    public void Builder_Fases_RuntimesProgramasEPastaPorUltimo()
    {
        var folder = Pkg("pasta");
        var chrome = Pkg("chrome") with { Source = PackageSource.Library, WingetId = "Google.Chrome", Mode = InstallMode.Silent };
        var vulkan = Pkg("vulkan") with { Source = PackageSource.Library, WingetId = "KhronosGroup.VulkanRT", Mode = InstallMode.Silent };
        var directx = Pkg("directx") with { Source = PackageSource.Library, WingetId = "direct:lib.directx", Mode = InstallMode.Silent };

        var manifest = Manifest(folder, chrome, vulkan, directx);

        Assert.Equal(["vulkan", "directx", "chrome", "pasta"], manifest.Packages.Select(static p => p.Id));
        Assert.Equal([InstallStage.Runtime, InstallStage.Runtime, InstallStage.Program, InstallStage.UserFolder], manifest.Packages.Select(static p => p.Stage));
    }

    [Fact]
    public async Task Run_Filtro_SoExecutaAFase()
    {
        var manifest = Manifest(Pkg("pasta"), Pkg("vk") with { Source = PackageSource.Library, WingetId = "KhronosGroup.VulkanRT" });
        var executor = new RecordingExecutor();
        var queue = await InstallationQueueService.OpenAsync(manifest, "h", executor, new MemoryStore(), _dir, CancellationToken.None);

        await queue.RunAsync(static p => p.Stage == InstallStage.Runtime, CancellationToken.None);

        Assert.Equal(["vk"], executor.Ran);
        Assert.False(queue.IsFinished);
    }

    private sealed class RecordingExecutor : IPackageExecutor
    {
        public List<string> Ran { get; } = [];

        public Task<PackageExecutionResult> ExecuteAsync(ManifestPackage package, string deploymentRoot, CancellationToken cancellationToken)
        {
            Ran.Add(package.Id);
            return Task.FromResult(new PackageExecutionResult(0, TimeSpan.Zero, null));
        }
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }
}
