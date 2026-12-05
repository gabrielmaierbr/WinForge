using System.Text;
using WinForge.Application.Deployment;
using WinForge.Core.Applications;
using WinForge.Deployment.Iso;
using WinForge.Deployment.Staging;
using WinForge.Unattend.Features;

namespace WinForge.Deployment.Tests.Staging;

public sealed class StagingTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "WinForgeTests", Guid.NewGuid().ToString("N"));

    private string Touch(string relative, string content = "x")
    {
        var p = Path.Combine(_dir, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        File.WriteAllText(p, content);
        return p;
    }

    [Fact]
    public void Oscdimg_BiosAndUefi_UsesBothBootEntries()
    {
        var args = OscdimgArguments.Build(@"C:\Stage", @"C:\Out\x.iso", "CCCOMA_X64FRE_PT-BR_DV9", bios: true, uefi: true);

        Assert.Equal(["-m", "-o", "-u2", "-udfver102", "-lCCCOMA_X64FRE_PT-BR_DV9",
            @"-bootdata:2#p0,e,bC:\Stage\boot\etfsboot.com#pEF,e,bC:\Stage\efi\microsoft\boot\efisys.bin", @"C:\Stage", @"C:\Out\x.iso"], args);
    }

    [Fact]
    public void Oscdimg_UefiOnly_SingleEntry()
    {
        var args = OscdimgArguments.Build(@"C:\S", @"C:\o.iso", "x", bios: false, uefi: true);

        Assert.Contains(@"-bootdata:1#pEF,e,bC:\S\efi\microsoft\boot\efisys.bin", args);
        Assert.Throws<InvalidOperationException>(() => OscdimgArguments.Build(@"C:\S", @"C:\o.iso", "x", false, false));
    }

    [Theory]
    [InlineData("Meu Windows 11!", "MEU_WINDOWS_11")]
    [InlineData("", "WINFORGE")]
    [InlineData("ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789", "ABCDEFGHIJKLMNOPQRSTUVWXYZ012345")]
    public void Oscdimg_SanitizeLabel(string label, string expected)
    {
        Assert.Equal(expected, OscdimgArguments.SanitizeLabel(label));
    }

    [Fact]
    public void Workspace_OnlyOwnedFoldersAreDeleted()
    {
        Directory.CreateDirectory(_dir);
        var ws = WorkspaceManager.Create(_dir, Guid.NewGuid());
        var stranger = Path.Combine(_dir, "nao-e-meu");
        Directory.CreateDirectory(stranger);
        var ro = Path.Combine(ws, "ro.txt");
        File.WriteAllText(ro, "x");
        File.SetAttributes(ro, FileAttributes.ReadOnly);

        WorkspaceManager.DeleteIfOwned(stranger);
        WorkspaceManager.DeleteIfOwned(ws);

        Assert.True(Directory.Exists(stranger));
        Assert.False(Directory.Exists(ws));
    }

    [Fact]
    public async Task Stager_CopiesHiddenAndReadOnlyFilesAsWritable()
    {
        var src = Path.Combine(_dir, "midia");
        Touch(@"midia\setup.exe", "abc");
        var hidden = Touch(@"midia\sources\oculto.bin", "12345");
        File.SetAttributes(hidden, FileAttributes.Hidden | FileAttributes.ReadOnly);
        var dst = Path.Combine(_dir, "stage");
        long reported = 0;

        await MediaStager.CopyAsync(src, dst, new Progress<long>(b => reported = b), CancellationToken.None);

        Assert.Equal("12345", File.ReadAllText(Path.Combine(dst, "sources", "oculto.bin")));
        Assert.Equal(FileAttributes.Normal, File.GetAttributes(Path.Combine(dst, "sources", "oculto.bin")));
        Assert.Equal(8, MediaStager.MeasureBytes(src));
    }

    [Fact]
    public async Task Payload_WritesScriptsWithBomInstallersAndHashedManifest()
    {
        var exe = Touch(@"instaladores\app.exe", "conteudo");
        var office = Touch(@"instaladores\Office\setup.exe", "s");
        Touch(@"instaladores\Office\Data\x.cab", "cab");
        var setupCenter = Touch(@"runtime\WinForge.SetupCenter.exe", "sc");
        var apps = new ApplicationsSettings(null,
        [
            new InstallerPackage("app", "App", PackageSource.LocalFolder, InstallerKind.Exe, exe, null, 8, InstallMode.Interactive, []),
            new InstallerPackage("office", "Office", PackageSource.LocalFolder, InstallerKind.Exe, office, Path.GetDirectoryName(office), 4, InstallMode.Custom, ["/configure"]),
            new InstallerPackage("fora", "Fora", PackageSource.LocalFolder, InstallerKind.Exe, exe, null, 8, InstallMode.Interactive, [], Include: false),
        ]);
        var stage = Path.Combine(_dir, "stage");

        var manifest = await OemPayloadBuilder.BuildAsync(stage, apps, [new GeneratedAsset(@"Scripts\Debloat.ps1", "Write-Host 'ok'")],
            setupCenter, null, Guid.NewGuid(), null, CancellationToken.None);

        var root = Path.Combine(stage, OemPayload.MediaRoot);
        var scriptBytes = File.ReadAllBytes(Path.Combine(root, "Scripts", "Debloat.ps1"));
        Assert.Equal(Encoding.UTF8.GetPreamble(), scriptBytes[..3]);
        Assert.True(File.Exists(Path.Combine(root, OemPayload.SetupCenterExe)));
        Assert.True(File.Exists(Path.Combine(root, @"Installers\office\Data\x.cab")));
        Assert.False(Directory.Exists(Path.Combine(root, @"Installers\fora")));
        Assert.Equal(["app", "office"], manifest.Packages.Select(static p => p.Id));
        Assert.All(manifest.Packages.SelectMany(static p => p.Files), static f => Assert.Matches("^[0-9A-F]{64}$", f.Sha256!));
        Assert.Equal(2, manifest.Packages[1].Files.Count);

        var written = DeploymentJson.ReadManifest(File.ReadAllText(Path.Combine(root, OemPayload.PackagesManifest)));
        Assert.Equal(manifest.DeploymentId, written.DeploymentId);
        Assert.Equal(@"Installers\office\setup.exe", written.Packages[1].RelativePath);
    }

    [Fact]
    public async Task Payload_QueueWithoutSetupCenter_Throws()
    {
        var exe = Touch(@"i\a.exe");
        var apps = new ApplicationsSettings(null, [new InstallerPackage("a", "A", PackageSource.LocalFolder, InstallerKind.Exe, exe, null, 1, InstallMode.Interactive, [])]);

        await Assert.ThrowsAsync<FileNotFoundException>(() =>
            OemPayloadBuilder.BuildAsync(Path.Combine(_dir, "s"), apps, [], null, null, Guid.NewGuid(), null, CancellationToken.None));
    }

    [Fact]
    public async Task Payload_SoBackupDeDrivers_CopiaBackupESetupCenter()
    {
        var setupCenter = Touch(@"rt\WinForge.SetupCenter.exe");
        var backup = Path.GetDirectoryName(Touch(@"bk\driver-backup.json"))!;
        Touch(@"bk\oem12\net.inf");
        Touch(@"bk\oem12\net.sys");
        var stage = Path.Combine(_dir, "stage-drv");

        var manifest = await OemPayloadBuilder.BuildAsync(stage, ApplicationsSettings.None, [], setupCenter, [backup], Guid.NewGuid(), null, CancellationToken.None);

        var root = Path.Combine(stage, OemPayload.MediaRoot);
        Assert.Empty(manifest.Packages);
        Assert.True(File.Exists(Path.Combine(root, OemPayload.SetupCenterExe)));
        Assert.True(File.Exists(Path.Combine(root, @"Drivers\bk\driver-backup.json")));
        Assert.True(File.Exists(Path.Combine(root, @"Drivers\bk\oem12\net.sys")));
        Assert.True(File.Exists(Path.Combine(root, OemPayload.PackagesManifest)));
    }

    [Fact]
    public async Task Payload_DoisBackupsDeDrivers_UmaSubpastaPorComputador()
    {
        var setupCenter = Touch(@"rt\WinForge.SetupCenter.exe");
        var a = Path.GetDirectoryName(Touch(@"pc1\Drivers-Notebook\driver-backup.json"))!;
        Touch(@"pc1\Drivers-Notebook\oem1\a.inf");
        var b = Path.GetDirectoryName(Touch(@"pc2\Drivers-Notebook\driver-backup.json"))!;
        Touch(@"pc2\Drivers-Notebook\oem2\b.inf");
        var stage = Path.Combine(_dir, "stage-drv2");

        await OemPayloadBuilder.BuildAsync(stage, ApplicationsSettings.None, [], setupCenter, [a, b], Guid.NewGuid(), null, CancellationToken.None);

        var root = Path.Combine(stage, OemPayload.MediaRoot);
        Assert.True(File.Exists(Path.Combine(root, @"Drivers\Drivers-Notebook\oem1\a.inf")));
        Assert.True(File.Exists(Path.Combine(root, @"Drivers\Drivers-Notebook-2\oem2\b.inf")));
        Assert.Equal(OemPayloadBuilder.MeasureFolder(a) + OemPayloadBuilder.MeasureFolder(b), OemPayloadBuilder.MeasureFolders([a, b]));
    }

    [Fact]
    public void CopyNetFx3Source_MediaWithCab_CopiesSxsIntoPayload()
    {
        Touch(@"stage\sources\sxs\microsoft-windows-netfx3-ondemand-package~31bf3856ad364e35~amd64~~.cab", "cab");
        Touch(@"stage\sources\sxs\pt-br\lp.cab", "lp");
        var stage = Path.Combine(_dir, "stage");

        var bytes = OemPayloadBuilder.CopyNetFx3Source(stage, CancellationToken.None);

        var target = Path.Combine(stage, OemPayload.MediaRoot, OemPayload.NetFx3Source);
        Assert.Equal(5, bytes);
        Assert.True(File.Exists(Path.Combine(target, "microsoft-windows-netfx3-ondemand-package~31bf3856ad364e35~amd64~~.cab")));
        Assert.True(File.Exists(Path.Combine(target, "pt-br", "lp.cab")));
    }

    [Fact]
    public void CopyNetFx3Source_MediaWithoutCab_CopiesNothing()
    {
        Touch(@"stage\sources\sxs\other.cab");
        var stage = Path.Combine(_dir, "stage");

        Assert.Equal(0, OemPayloadBuilder.CopyNetFx3Source(stage, CancellationToken.None));
        Assert.False(Directory.Exists(Path.Combine(stage, OemPayload.MediaRoot, OemPayload.NetFx3Source)));
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            foreach (var f in Directory.EnumerateFiles(_dir, "*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0 }))
            {
                File.SetAttributes(f, FileAttributes.Normal);
            }

            Directory.Delete(_dir, recursive: true);
        }
    }
}
