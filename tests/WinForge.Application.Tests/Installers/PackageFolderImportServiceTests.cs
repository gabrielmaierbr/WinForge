using WinForge.Application.Installers;
using WinForge.Core.Applications;
using WinForge.Core.Contracts;

namespace WinForge.Application.Tests.Installers;

public sealed class PackageFolderImportServiceTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "WinForgeTests", Guid.NewGuid().ToString("N"));

    private sealed class FakeSignatures : ISignatureInspector
    {
        public Task<string?> GetValidSignerAsync(string path, CancellationToken cancellationToken) =>
            Task.FromResult(path.Contains("chrome", StringComparison.OrdinalIgnoreCase) ? "Google LLC" : null);
    }

    private void Touch(string relative, int size = 10)
    {
        var p = Path.Combine(_dir, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        File.WriteAllBytes(p, new byte[size]);
    }

    private static PackageFolderImportService Service => new(new FakeSignatures());

    [Fact]
    public async Task Import_LooseFilesAndSubfolders_NothingIncluded()
    {
        Touch("Chrome.msi", 100);
        Touch("7zip.exe", 20);
        Touch("leia-me.txt");
        Touch(@"Office\setup.exe", 5);
        Touch(@"Office\configuration.xml", 7);
        Touch(@"Office\Data\x.cab", 50);
        Touch(@"Vazia\documento.pdf");

        var result = await Service.ImportAsync(_dir, CancellationToken.None);

        Assert.Equal(["7zip", "Chrome", "Office"], result.Packages.Select(static p => p.Name));
        Assert.All(result.Packages, static p => Assert.False(p.Include));
        var chrome = result.Packages.Single(static p => p.Name == "Chrome");
        Assert.Equal(InstallerKind.Msi, chrome.Kind);
        Assert.Equal(InstallMode.Silent, chrome.Mode);
        Assert.Equal("Google LLC", chrome.Signer);
        var office = result.Packages.Single(static p => p.Name == "Office");
        Assert.Equal(InstallerKind.Exe, office.Kind);
        Assert.Equal(InstallMode.Interactive, office.Mode);
        Assert.EndsWith(@"Office\setup.exe", office.MainFile, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(62, office.SizeBytes);
        Assert.Single(result.Notes, static n => n.Contains("Vazia", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Import_SubfolderWithManyExesAndNoSetup_IsIgnored()
    {
        Touch(@"Ferramentas\a.exe");
        Touch(@"Ferramentas\b.exe");

        var result = await Service.ImportAsync(_dir, CancellationToken.None);

        Assert.Empty(result.Packages);
        Assert.Contains(result.Notes, static n => n.Contains("Ferramentas", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Import_DoesNotModifyFolder()
    {
        Touch("app.exe");
        var before = Directory.GetFiles(_dir, "*", SearchOption.AllDirectories).Select(File.GetLastWriteTimeUtc).ToList();

        await Service.ImportAsync(_dir, CancellationToken.None);

        Assert.Equal(before, Directory.GetFiles(_dir, "*", SearchOption.AllDirectories).Select(File.GetLastWriteTimeUtc));
    }

    [Fact]
    public async Task Merge_KeepsUserChoicesRemovesMissingAndAddsNewUnchecked()
    {
        Touch("a.exe");
        Touch("b.exe");
        var first = (await Service.ImportAsync(_dir, CancellationToken.None)).Packages;
        var edited = first.Select(static p => p.Name == "a" ? p with { Include = true, Mode = InstallMode.Silent, Arguments = ["/S"] } : p).ToList();
        var library = new InstallerPackage("lib", "Lib", PackageSource.Library, InstallerKind.Msi, @"C:\cache\x.msi", null, 1, InstallMode.Silent, []);
        edited.Add(library);

        File.Delete(Path.Combine(_dir, "b.exe"));
        Touch("c.exe");
        var second = (await Service.ImportAsync(_dir, CancellationToken.None)).Packages;

        var merged = PackageFolderImportService.Merge(edited, second);

        Assert.Equal(["a", "Lib", "c"], merged.Select(static p => p.Name));
        var a = merged[0];
        Assert.True(a.Include);
        Assert.Equal(["/S"], a.Arguments);
        Assert.False(merged[2].Include);
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }
}
