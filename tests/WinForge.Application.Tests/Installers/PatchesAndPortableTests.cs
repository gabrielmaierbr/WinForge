using System.IO.Compression;
using WinForge.Application.Deployment;
using WinForge.Application.Installers;
using WinForge.Core.Applications;
using WinForge.Core.Deployment;
using WinForge.Core.Validation;

namespace WinForge.Application.Tests.Installers;

public sealed class PatchesAndPortableTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "WinForgeTests", Guid.NewGuid().ToString("N"));

    private static LibraryApp App(string id) => AppLibraryCatalog.All.Single(a => a.Id == id);

    private static WingetManifestInfo Manifest(string type) => new("X.Y", "X", "1.0", type, null, null, null);

    private static InstallerPackage Lib(string id, string wingetId) =>
        new(id, id, PackageSource.Library, InstallerKind.Exe, $@"C:\c\{id}.exe", null, 1, InstallMode.Silent, ["/S"], WingetId: wingetId);

    [Fact]
    public void Catalog_PatchesCategory_LastWithValidLinks()
    {
        Assert.Equal("Patches", AppLibraryCatalog.Categories[^1]);
        foreach (var app in AppLibraryCatalog.All.Where(static a => a.Category == "Patches"))
        {
            Assert.NotNull(app.Requires);
            Assert.Contains(AppLibraryCatalog.All, a => a.Id == app.Requires);
            Assert.NotNull(app.RunArguments);
        }

        Assert.Equal("lib.vencord", App("lib.equicord").Excludes);
        Assert.Equal("lib.equicord", App("lib.vencord").Excludes);
    }

    [Fact]
    public void Catalog_NanaZip_RightAfter7Zip()
    {
        var list = AppLibraryCatalog.All.ToList();
        Assert.Equal(list.FindIndex(static a => a.Id == "lib.7zip") + 1, list.FindIndex(static a => a.Id == "lib.nanazip"));
    }

    [Theory]
    [InlineData("portable", null, true)]
    [InlineData("zip", null, false)]
    [InlineData("zip", "lib.spicetify", true)]
    [InlineData("pwa", null, false)]
    public void IsSupported_PortableAndZip_DependsOnItem(string type, string? appId, bool expected) =>
        Assert.Equal(expected, LibraryPackageFactory.IsSupported(type, appId is null ? null : App(appId)));

    [Fact]
    public void Create_PortableWithoutArguments_PortableKind()
    {
        var p = LibraryPackageFactory.Create(App("lib.gamingrepair"), "Microsoft.Gaming.GamingServicesRepairTool", Manifest("portable"),
            @"C:\c\GamingRepairTool.exe", 1, "Microsoft", new HashSet<string>());

        Assert.Equal(InstallerKind.Portable, p.Kind);
        Assert.Empty(p.Arguments);
        Assert.False(p.RunAsUser);
    }

    [Fact]
    public void Create_PatchPortable_RunsWithFixedArgumentsAsUser()
    {
        var p = LibraryPackageFactory.Create(App("lib.vencord"), "Vendicated.Vencord", Manifest("portable"),
            @"C:\c\VencordInstallerCli.exe", 1, null, new HashSet<string>());

        Assert.Equal(InstallerKind.Exe, p.Kind);
        Assert.Equal(InstallMode.Custom, p.Mode);
        Assert.Equal(["-install", "-branch", "auto"], p.Arguments);
        Assert.True(p.RunAsUser);
        Assert.True(p.RequiresNetwork);
    }

    [Fact]
    public void Create_PatchWithPrepare_ManifestCarriesPrepare()
    {
        var p = LibraryPackageFactory.Create(App("lib.vencord"), "Vendicated.Vencord", Manifest("portable"),
            @"C:\c\VencordInstallerCli.exe", 1, null, new HashSet<string>());

        var manifest = PackagesManifestBuilder.Build(new ApplicationsSettings(null, [p]), Guid.NewGuid());

        Assert.Equal(PatchPrepare.Discord, p.Prepare);
        Assert.Equal(PatchPrepare.Discord, Assert.Single(manifest.Packages).Prepare);
        Assert.Null(LibraryPackageFactory.Create(App("lib.gamingrepair"), "Microsoft.Gaming.GamingServicesRepairTool", Manifest("portable"),
            @"C:\c\GamingRepairTool.exe", 1, "Microsoft", new HashSet<string>()).Prepare);
    }

    [Fact]
    public void StageOf_Patch_InstalledAfterUserFolder()
    {
        var discord = Lib("discord", "Discord.Discord");
        var vencord = Lib("vencord", "Vendicated.Vencord");
        var local = new InstallerPackage("local", "Local", PackageSource.LocalFolder, InstallerKind.Exe, @"C:\i\l.exe", null, 1, InstallMode.Interactive, []);

        var manifest = PackagesManifestBuilder.Build(new ApplicationsSettings(null, [vencord, local, discord]), Guid.NewGuid());

        Assert.Equal(InstallStage.Patch, PackagesManifestBuilder.StageOf(vencord));
        Assert.Equal(["discord", "local", "vencord"], manifest.Packages.Select(static p => p.Id));
    }

    [Fact]
    public void ValidatePatches_WithoutDiscord_Warning()
    {
        var issues = ApplicationsValidator.ValidatePatches(new ApplicationsSettings(null, [Lib("vencord", "Vendicated.Vencord")])).ToList();

        var issue = Assert.Single(issues);
        Assert.Equal("apps.patchWithoutTarget", issue.Code);
        Assert.Equal(ValidationSeverity.Warning, issue.Severity);
    }

    [Fact]
    public void ValidatePatches_VencordAndEquicord_Error()
    {
        var issues = ApplicationsValidator.ValidatePatches(new ApplicationsSettings(null,
            [Lib("discord", "Discord.Discord"), Lib("vencord", "Vendicated.Vencord"), Lib("equicord", "Equicord.Equilotl")])).ToList();

        var issue = Assert.Single(issues);
        Assert.Equal("apps.patchConflict", issue.Code);
    }

    [Fact]
    public void ZipExtract_FindsExecutableAndFolder()
    {
        Directory.CreateDirectory(_dir);
        var zip = Path.Combine(_dir, "spicetify.zip");
        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            using (var w = new StreamWriter(archive.CreateEntry("spicetify.exe").Open()))
            {
                w.Write("exe");
            }

            using (var w = new StreamWriter(archive.CreateEntry("Themes/x.css").Open()))
            {
                w.Write("css");
            }
        }

        var (main, folder) = ZipPackage.Extract(zip, "spicetify.exe");

        Assert.Equal(Path.Combine(_dir, ZipPackage.FolderName, "spicetify.exe"), main);
        Assert.True(File.Exists(Path.Combine(folder, "Themes", "x.css")));
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }
}
