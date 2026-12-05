using WinForge.Core.Applications;
using WinForge.Core.Project;

namespace WinForge.Core.Tests.Applications;

public class ApplicationsTests
{
    private static InstallerPackage Exe(string id, InstallMode mode, params string[] args) =>
        new(id, id, PackageSource.LocalFolder, InstallerKind.Exe, $@"C:\i\{id}.exe", null, 10, mode, args, Signer: "Fornecedor");

    [Theory]
    [InlineData("/S", new[] { "/S" })]
    [InlineData("/configure config.xml", new[] { "/configure", "config.xml" })]
    [InlineData("/D=\"C:\\Program Files\\App\" /S", new[] { "/D=C:\\Program Files\\App", "/S" })]
    [InlineData("  ", new string[0])]
    [InlineData("\"\"", new[] { "" })]
    public void ArgumentLine_Split_GroupsQuotes(string line, string[] expected)
    {
        Assert.Equal(expected, ArgumentLine.Split(line));
    }

    [Fact]
    public void ArgumentLine_JoinThenSplit_RoundTrips()
    {
        string[] args = ["/S", "/D=C:\\Program Files\\App", "--x"];

        Assert.Equal(args, ArgumentLine.Split(ArgumentLine.Join(args)));
    }

    [Fact]
    public void PackageId_FromName_IsSafeAndUnique()
    {
        var taken = new HashSet<string>();

        Assert.Equal("chrome-msi", PackageId.FromName("Chrome.msi", taken));
        Assert.Equal("chrome-msi-2", PackageId.FromName("Chrome.msi", taken));
        Assert.Equal("acao-setup-exe", PackageId.FromName("Ação Setup.exe", taken));
        Assert.Equal("pacote", PackageId.FromName("***", taken));
    }

    [Fact]
    public void Validate_SilentExeWithoutArguments_IsError()
    {
        var settings = new ApplicationsSettings(null, [Exe("app", InstallMode.Silent)]);

        Assert.Contains(ApplicationsValidator.Validate(settings), static i => i.Code == "apps.silentWithoutArguments" && i.IsError);
    }

    [Fact]
    public void Validate_InteractiveExe_IsValid()
    {
        var settings = new ApplicationsSettings(null, [Exe("app", InstallMode.Interactive)]);

        Assert.Empty(ApplicationsValidator.Validate(settings));
    }

    [Fact]
    public void Validate_ExcludedPackage_IsIgnored()
    {
        var settings = new ApplicationsSettings(null, [Exe("app", InstallMode.Silent) with { Include = false }]);

        Assert.Empty(ApplicationsValidator.Validate(settings));
    }

    [Fact]
    public void Validate_MsiWithReservedSwitch_Warns()
    {
        var msi = new InstallerPackage("m", "M", PackageSource.LocalFolder, InstallerKind.Msi, @"C:\m.msi", null, 1, InstallMode.Silent, ["/qn", "ALLUSERS=1"], Signer: "X");

        var issue = Assert.Single(ApplicationsValidator.Validate(new ApplicationsSettings(null, [msi])));
        Assert.Equal("apps.msiReservedSwitch", issue.Code);
    }

    [Fact]
    public void Validate_Unsigned_Warns()
    {
        var settings = new ApplicationsSettings(null, [Exe("app", InstallMode.Interactive) with { Signer = null }]);

        Assert.Equal("apps.unsigned", Assert.Single(ApplicationsValidator.Validate(settings)).Code);
    }

    [Fact]
    public void Library_UniqueIdsKnownCategoriesAndOnlyBrowsersFeatured()
    {
        var all = AppLibraryCatalog.All;
        var wingetIds = all.SelectMany(static a => a.WingetIds).ToList();

        Assert.Equal(all.Count, all.Select(static a => a.Id).Distinct().Count());
        Assert.Equal(wingetIds.Count, wingetIds.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(all, static a => Assert.Contains(a.Category, AppLibraryCatalog.Categories));
        // Exatamente uma origem: winget, download direto ou recurso do Windows (da própria ISO).
        Assert.All(all, static a => Assert.Equal(1, (a.WingetIds.Count > 0 ? 1 : 0) + (a.Direct is not null ? 1 : 0) + (a.WindowsFeature is not null ? 1 : 0)));
        Assert.Equal(["Google Chrome", "Mozilla Firefox", "Brave Browser", "Zen Browser", "Waterfox"],
            all.Where(static a => a.Featured).Select(static a => a.Name));
    }

    [Fact]
    public void Library_SecoesIaEIde_DepoisDeUtilitarios()
    {
        Assert.Equal(["Utilitários", "IA", "IDE", "Patches"], AppLibraryCatalog.Categories.TakeLast(4));
        Assert.Equal(["Anthropic.Claude", "Google.Antigravity", "OpenAI.ChatGPT", "Anomaly.OpenCode.Desktop"],
            AppLibraryCatalog.All.Where(static a => a.Category == "IA").SelectMany(static a => a.WingetIds));
        Assert.Equal(["Microsoft.VisualStudioCode", "VSCodium.VSCodium", "Google.AntigravityIDE"],
            AppLibraryCatalog.All.Where(static a => a.Category == "IDE").SelectMany(static a => a.WingetIds));
    }

    [Fact]
    public void Library_OfficeAfterBrowsersAndNewUtilities()
    {
        Assert.Equal(["Runtimes", "Navegadores", "Office"], AppLibraryCatalog.Categories.Take(3));
        Assert.Equal(["TheDocumentFoundation.LibreOffice", "Kingsoft.WPSOffice", "ONLYOFFICE.DesktopEditors"],
            AppLibraryCatalog.All.Where(static a => a.Category == "Office").SelectMany(static a => a.WingetIds));
        var utilities = AppLibraryCatalog.All.Where(static a => a.Category == "Utilitários").SelectMany(static a => a.WingetIds).ToList();
        foreach (var id in new[] { "WinSCP.WinSCP", "Notepad++.Notepad++", "Git.Git", "PuTTY.PuTTY", "OBSProject.OBSStudio", "Docker.DockerDesktop", "OpenJS.NodeJS" })
        {
            Assert.Contains(id, utilities);
        }
    }

    [Fact]
    public void Library_VisualCppPackHas12PackagesAndDotNetHas3()
    {
        Assert.Equal(12, AppLibraryCatalog.All.Single(static a => a.Name == "Visual C++ Pack").WingetIds.Count);
        Assert.Equal(3, AppLibraryCatalog.All.Single(static a => a.Name == ".NET Desktop Runtimes").WingetIds.Count);
    }

    [Theory]
    [InlineData(@"C:\x\a.msi", InstallerKind.Msi)]
    [InlineData(@"C:\x\a.EXE", InstallerKind.Exe)]
    [InlineData(@"C:\x\dx.appx", InstallerKind.Msix)]
    [InlineData(@"C:\x\app.msixbundle", InstallerKind.Msix)]
    public void InstallerFiles_KindByExtension(string path, InstallerKind expected)
    {
        Assert.Equal(expected, InstallerFiles.KindOf(path));
        Assert.True(InstallerFiles.IsInstaller(path));
    }

    [Fact]
    public void Library_PortableAppsRemovedAndAllSupported()
    {
        var names = AppLibraryCatalog.All.Select(static a => a.Name).ToList();

        Assert.DoesNotContain("Roblox Player", names);
        Assert.DoesNotContain("Ventoy", names);
        Assert.DoesNotContain("OCCT", names);
        Assert.Contains("Hydra Launcher", names);
        Assert.All(AppLibraryCatalog.All, static a => Assert.True(a.IsSupported));
    }

    [Fact]
    public void Library_DirectXUsesClassicRedistWithPinnedHash()
    {
        var dx = AppLibraryCatalog.All.Single(static a => a.Id == "lib.directx").Direct;

        Assert.NotNull(dx);
        Assert.StartsWith("https://download.microsoft.com/", dx.Url, StringComparison.Ordinal);
        Assert.Equal(64, dx.Sha256.Length);
        Assert.Equal("DXSETUP.exe", dx.MainFile);
        Assert.Equal(["/silent"], dx.Arguments);
    }

    [Fact]
    public void Library_PerUserInstallersRunAsUser_IconsAreBundled()
    {
        Assert.Equal(["Spotify", "Claude", "Antigravity", "OpenCode Desktop", "Visual Studio Code", "VSCodium", "Antigravity IDE", "Equicord", "Vencord", "Spicetify"],
            AppLibraryCatalog.All.Where(static a => a.RunAsUser).Select(static a => a.Name));
        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "WinForge.slnx")))
        {
            root = Path.GetDirectoryName(root.TrimEnd(Path.DirectorySeparatorChar))!;
        }

        var icons = Path.Combine(root, "src", "WinForge.Studio", "Assets", "LibraryIcons");
        Assert.All(AppLibraryCatalog.All, a =>
        {
            Assert.NotNull(a.IconUrl);
            Assert.StartsWith("bundled:", a.IconUrl, StringComparison.Ordinal);
            Assert.True(File.Exists(Path.Combine(icons, a.IconUrl["bundled:".Length..])), a.IconUrl);
        });
    }

    [Fact]
    public void Project_DefaultApplications_IsEmptyAndValid()
    {
        var project = new WinForgeProject();

        Assert.Empty(project.Applications.Packages);
        Assert.True(ProjectValidator.Validate(project).IsValid);
    }
}
