using WinForge.Application.Installers;
using WinForge.Core.Applications;

namespace WinForge.Application.Tests.Installers;

public class WingetTests
{
    private const string NullsoftManifest = """
        # Created using wingetcreate
        PackageIdentifier: 7zip.7zip
        PackageVersion: 24.09
        PackageName: 7-Zip
        InstallerType: exe
        Installers:
        - Architecture: x64
          InstallerType: nullsoft
          Scope: machine
          InstallerUrl: https://example.invalid/7z2409-x64.exe
          InstallerSha256: ABCDEF
          InstallerSwitches:
            Silent: /S
            SilentWithProgress: /S
        ManifestType: singleton
        """;

    private const string WixManifest = """
        PackageIdentifier: Google.Chrome
        PackageVersion: "131.0.6778.86"
        Installers:
        - Architecture: x64
          InstallerType: wix
          Scope: machine
        """;

    private const string InnoNoSwitches = """
        PackageIdentifier: Exemplo.Inno
        PackageVersion: 1.0
        InstallerType: inno
        """;

    private const string PlainExe = """
        PackageIdentifier: Exemplo.Exe
        PackageVersion: 2.0
        InstallerType: exe # instalador proprietário
        """;

    private static readonly LibraryApp App = new("lib.7zip", "7-Zip", "Utilitários", ["7zip.7zip"]);

    [Fact]
    public void Parse_UsesInstallerLevelValues()
    {
        var info = WingetManifestReader.Parse(NullsoftManifest);

        Assert.Equal("7zip.7zip", info.PackageIdentifier);
        Assert.Equal("24.09", info.PackageVersion);
        Assert.Equal("nullsoft", info.InstallerType);
        Assert.Equal("/S", info.Silent);
    }

    [Fact]
    public void Parse_UnquotesAndStripsComments()
    {
        Assert.Equal("131.0.6778.86", WingetManifestReader.Parse(WixManifest).PackageVersion);
        Assert.Equal("exe", WingetManifestReader.Parse(PlainExe).InstallerType);
    }

    [Fact]
    public void Create_Nullsoft_IsSilentWithManifestSwitches()
    {
        var p = LibraryPackageFactory.Create(App, "7zip.7zip", WingetManifestReader.Parse(NullsoftManifest), @"C:\cache\7z.exe", 1500, "Igor Pavlov", new HashSet<string>());

        Assert.Equal(InstallerKind.Exe, p.Kind);
        Assert.Equal(InstallMode.Silent, p.Mode);
        Assert.Equal(["/S"], p.Arguments);
        Assert.Equal(PackageSource.Library, p.Source);
        Assert.Equal("7-Zip 24.09", p.Name);
        Assert.Equal("7zip.7zip", p.WingetId);
    }

    [Fact]
    public void Create_Wix_IsMsiWithoutExtraArguments()
    {
        var chrome = new LibraryApp("lib.chrome", "Google Chrome", "Navegadores", ["Google.Chrome"]);

        var p = LibraryPackageFactory.Create(chrome, "Google.Chrome", WingetManifestReader.Parse(WixManifest), @"C:\cache\chrome.msi", 1, null, new HashSet<string>());

        Assert.Equal(InstallerKind.Msi, p.Kind);
        Assert.Equal(InstallMode.Silent, p.Mode);
        Assert.Empty(p.Arguments);
    }

    [Fact]
    public void Create_InnoWithoutSwitches_UsesKnownDefault()
    {
        var p = LibraryPackageFactory.Create(App, "7zip.7zip", WingetManifestReader.Parse(InnoNoSwitches), @"C:\cache\x.exe", 1, null, new HashSet<string>());

        Assert.Equal(["/SP-", "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART"], p.Arguments);
    }

    [Fact]
    public void Create_UnknownExe_IsInteractive()
    {
        var p = LibraryPackageFactory.Create(App, "7zip.7zip", WingetManifestReader.Parse(PlainExe), @"C:\cache\x.exe", 1, null, new HashSet<string>());

        Assert.Equal(InstallMode.Interactive, p.Mode);
        Assert.Empty(p.Arguments);
    }

    [Fact]
    public void Create_MultiPackageItem_UsesManifestPackageName()
    {
        var pack = new LibraryApp("lib.vcredist", "Visual C++ Pack", "Runtimes", ["Microsoft.VCRedist.2005.x64", "Microsoft.VCRedist.2005.x86"]);
        var manifest = WingetManifestReader.Parse("""
            PackageIdentifier: Microsoft.VCRedist.2005.x64
            PackageName: Microsoft Visual C++ 2005 Redistributable (x64)
            PackageVersion: 8.0
            InstallerType: exe
            Silent: /Q
            """);

        var p = LibraryPackageFactory.Create(pack, "Microsoft.VCRedist.2005.x64", manifest, @"C:\cc.exe", 1, "Microsoft Corporation", new HashSet<string>());

        Assert.Equal("Microsoft Visual C++ 2005 Redistributable (x64) 8.0", p.Name);
        Assert.Equal("Microsoft.VCRedist.2005.x64", p.WingetId);
        Assert.Equal(["/q"], p.Arguments);
    }

    // Trecho real do manifesto do Visual C++ 2008 x64 (winget download): o .exe declara "wix" só em AppsAndFeaturesEntries.
    private const string VcRedist2008X64 = """
        PackageIdentifier: Microsoft.VCRedist.2008.x64
        PackageVersion: 9.0.30729.6161
        PackageName: Microsoft Visual C++ 2008 Redistributable - x64
        Localization:
          PackageName: Nome em outro idioma
          Publisher: Microsoft Corporation
        Installers:
          InstallerType: exe
          InstallerUrl: https://download.microsoft.com/vcredist_x64.exe
          Scope: machine
          AppsAndFeaturesEntries:
          - DisplayName: Microsoft Visual C++ 2008 Redistributable - x64 9.0.30729.6161
            InstallerType: wix
            ProductCode: '{5FCE6D76-F5DC-37AB-B2B8-22AB8CEDB1D4}'
          ExpectedReturnCodes:
          - InstallerReturnCode: 1601
            ReturnResponse: contactSupport
          InstallerSwitches:
            Custom: /norestart
            Silent: /qn
            SilentWithProgress: /qb
        ManifestType: singleton
        """;

    [Fact]
    public void Parse_AppsAndFeaturesAndLocalization_Ignored()
    {
        var m = WingetManifestReader.Parse(VcRedist2008X64);

        Assert.Equal("exe", m.InstallerType);
        Assert.Equal("Microsoft Visual C++ 2008 Redistributable - x64", m.PackageName);
        Assert.Equal("/qn", m.Silent);
        Assert.Equal("/norestart", m.Custom);
    }

    [Fact]
    public void Create_VcRedist2008X64_IsExeNotMsi()
    {
        var p = LibraryPackageFactory.Create(AppLibraryCatalog.All.Single(static a => a.Id == "lib.vcredist"), "Microsoft.VCRedist.2008.x64",
            WingetManifestReader.Parse(VcRedist2008X64), @"C:\cache\vcredist_x64.exe", 1, "Microsoft Corporation", new HashSet<string>());

        Assert.Equal(InstallerKind.Exe, p.Kind);
        Assert.Equal(["/qn", "/norestart"], p.Arguments);
        Assert.DoesNotContain(ApplicationsValidator.Validate(new ApplicationsSettings(null, [p])), static i => i.Code == "apps.msiReservedSwitch");
    }

    [Fact]
    public void Create_VcRedist2005_IgnoresIExpressCommandLine()
    {
        var manifest = WingetManifestReader.Parse("""
            PackageIdentifier: Microsoft.VCRedist.2005.x86
            PackageVersion: 8.0.61000
            InstallerType: exe
            InstallerSwitches:
              Custom: /norestart"
              Silent: /Q /C:"msiexec /i ""vcredist.msi"" /quiet
            """);

        var p = LibraryPackageFactory.Create(AppLibraryCatalog.All.Single(static a => a.Id == "lib.vcredist"), "Microsoft.VCRedist.2005.x86",
            manifest, @"C:\cache\vcredist_x86.exe", 1, "Microsoft Corporation", new HashSet<string>());

        Assert.Equal(["/q"], p.Arguments);
        Assert.Equal(InstallMode.Silent, p.Mode);
    }

    [Fact]
    public void Create_Msix_IsSilentWithoutArgumentsAndKeepsDependencyFolder()
    {
        var dx = new LibraryApp("lib.directx", "DirectX Runtimes", "Runtimes", ["Microsoft.DirectX"]);
        var manifest = WingetManifestReader.Parse("""
            PackageIdentifier: Microsoft.DirectX
            PackageVersion: 9.29
            InstallerType: msix
            """);

        var p = LibraryPackageFactory.Create(dx, "Microsoft.DirectX", manifest, @"C:\cache\dx\dx.appx", 1, "Microsoft Corporation", new HashSet<string>(), @"C:\cache\dx");

        Assert.Equal(InstallerKind.Msix, p.Kind);
        Assert.Equal(InstallMode.Silent, p.Mode);
        Assert.Empty(p.Arguments);
        Assert.Equal(@"C:\cache\dx", p.PackageFolder);
        Assert.False(p.RunAsUser);
    }

    [Fact]
    public void CreateDirect_DirectX_UsesFolderSilentArgsAndSourceId()
    {
        var dx = AppLibraryCatalog.All.Single(static a => a.Id == "lib.directx");

        var p = LibraryPackageFactory.CreateDirect(dx, "C:/cache/direct/lib.directx/extraido/DXSETUP.exe", "C:/cache/direct/lib.directx/extraido", 98, "Microsoft Corporation", new HashSet<string>());

        Assert.Equal(InstallerKind.Exe, p.Kind);
        Assert.Equal(InstallMode.Silent, p.Mode);
        Assert.Equal(["/silent"], p.Arguments);
        Assert.Equal("C:/cache/direct/lib.directx/extraido", p.PackageFolder);
        Assert.Equal("direct:lib.directx", p.WingetId);
        Assert.StartsWith("DirectX Runtimes 9.29", p.Name, StringComparison.Ordinal);
    }

    [Fact]
    public void Create_RunAsUserApp_MarksExePackage()
    {
        var spotify = new LibraryApp("lib.spotify", "Spotify", "Players", ["Spotify.Spotify"], RunAsUser: true);

        var p = LibraryPackageFactory.Create(spotify, "Spotify.Spotify", WingetManifestReader.Parse(PlainExe), @"C:\cache\s.exe", 1, null, new HashSet<string>());

        Assert.True(p.RunAsUser);
        Assert.Equal(InstallerKind.Exe, p.Kind);
    }

    [Theory]
    [InlineData("msix", true)]
    [InlineData("appx", true)]
    [InlineData("zip", false)]
    [InlineData("nullsoft", true)]
    [InlineData(null, true)]
    public void IsSupported_RejectsStoreAndPortable(string? type, bool expected)
    {
        Assert.Equal(expected, LibraryPackageFactory.IsSupported(type));
    }
}
