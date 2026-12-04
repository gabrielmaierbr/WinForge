using WinForge.Application.UserData;
using WinForge.Core.UserData;

namespace WinForge.Application.Tests.UserData;

public sealed class UserDataBackupTests : IDisposable
{
    private const string Bookmarks = """
        {"roots":{"bookmark_bar":{"type":"folder","name":"Barra","children":[{"type":"url","name":"Banco","url":"https://banco.com.br"}]},"other":{"type":"folder","children":[]}},"version":1}
        """;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "WinForgeTests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    /// <summary>Usuário falso: pastas, Chrome com dois perfis, Firefox e um .pst.</summary>
    private UserDataPaths CreateUser(string name)
    {
        var home = Path.Combine(_root, name);
        var folders = UserDataCatalog.Folders.ToDictionary(static f => f.Id, f => Path.Combine(home, f.Id.Split('.')[1]));
        foreach (var folder in folders.Values)
        {
            Directory.CreateDirectory(folder);
        }

        return new UserDataPaths(folders, Path.Combine(home, "Local"), Path.Combine(home, "Roaming"));
    }

    private static void Write(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    private UserDataPaths CreateOldComputer()
    {
        var paths = CreateUser("antigo");
        Write(Path.Combine(paths.Folder("folder.documents")!, "contrato.docx"), "contrato");
        Write(Path.Combine(paths.Folder("folder.documents")!, "Notas", "lista.txt"), "lista");
        Write(Path.Combine(paths.Folder("folder.desktop")!, "foto.jpg"), "foto");
        var chrome = Path.Combine(paths.LocalAppData, "Google", "Chrome", "User Data");
        Write(Path.Combine(chrome, "Default", "Bookmarks"), Bookmarks);
        Write(Path.Combine(chrome, "Profile 1", "Bookmarks"), Bookmarks);
        Write(Path.Combine(chrome, "Local State"), """{"profile":{"info_cache":{"Default":{"name":"Pessoal"},"Profile 1":{"name":"Trabalho"}}}}""");
        var firefox = Path.Combine(paths.RoamingAppData, "Mozilla", "Firefox");
        Write(Path.Combine(firefox, "Profiles", "abc123.default-release", "places.sqlite"), "sqlite");
        Write(Path.Combine(paths.LocalAppData, "Microsoft", "Outlook", "email.pst"), "pst");
        return paths;
    }

    [Fact]
    public void Find_OldComputer_ListsFoldersBrowsersAndOutlook()
    {
        var sources = UserDataScanner.Find(CreateOldComputer());

        Assert.Equal(6, sources.Count(static s => s.Kind == UserDataKind.Folder));
        Assert.Contains(sources, static s => s.Label == "Favoritos — Google Chrome (Pessoal)" && s.ProfileFolder == "Default");
        Assert.Contains(sources, static s => s.Label == "Favoritos — Google Chrome (Trabalho)" && s.ProfileFolder == "Profile 1");
        Assert.Contains(sources, static s => s.Label == "Favoritos — Mozilla Firefox" && s.BrowserId == "firefox");
        Assert.Contains(sources, static s => s.Kind == UserDataKind.OutlookData);
        Assert.DoesNotContain(sources, static s => s.BrowserId == "edge");
    }

    [Fact]
    public async Task BackupThenRestore_NewComputer_RestoresWithoutOverwriting()
    {
        var old = CreateOldComputer();
        var sources = UserDataScanner.Find(old);
        var target = Path.Combine(_root, "pendrive", "Dados");

        var manifest = await UserDataBackupService.BackupAsync(sources, target, "PC-ANTIGO", "cliente", DateTime.UtcNow, null, CancellationToken.None);

        Assert.Equal(sources.Count, manifest.Items.Count);
        Assert.Equal(2, manifest.Items.Single(static i => i.Id == "folder.documents").Files);
        Assert.True(File.Exists(Path.Combine(target, "bookmarks.chrome.Default", UserDataBackupService.BookmarksHtmlName)));
        var found = await UserDataBackupService.FindAsync(Path.Combine(_root, "pendrive"), CancellationToken.None);
        Assert.NotNull(found);
        Assert.Equal(target, found.Value.Folder);

        // Computador novo: um arquivo com o mesmo nome e conteúdo diferente; Chrome já aberto uma vez (perfil vazio).
        var fresh = CreateUser("novo");
        Write(Path.Combine(fresh.Folder("folder.documents")!, "contrato.docx"), "outro conteúdo");
        Directory.CreateDirectory(Path.Combine(fresh.LocalAppData, "Google", "Chrome", "User Data", "Default"));

        var results = await UserDataRestoreService.RestoreAsync(found.Value.Folder, found.Value.Manifest,
            [.. manifest.Items.Select(static i => i.Id)], fresh, static _ => false, null, CancellationToken.None);

        var documents = fresh.Folder("folder.documents")!;
        Assert.Equal("outro conteúdo", File.ReadAllText(Path.Combine(documents, "contrato.docx")));
        Assert.Equal("contrato", File.ReadAllText(Path.Combine(documents, "contrato (backup).docx")));
        Assert.Equal("lista", File.ReadAllText(Path.Combine(documents, "Notas", "lista.txt")));
        Assert.Equal("ok", results.Single(static r => r.Id == "bookmarks.chrome.Default").Kind);
        Assert.Equal(Bookmarks, File.ReadAllText(Path.Combine(fresh.LocalAppData, "Google", "Chrome", "User Data", "Default", "Bookmarks")));
        // Perfil "Trabalho" ainda não existe no computador novo: fica o arquivo para importar.
        Assert.Equal("warn", results.Single(static r => r.Id == "bookmarks.chrome.Profile 1").Kind);
        Assert.True(Directory.EnumerateFiles(Path.Combine(fresh.Folder("folder.desktop")!, UserDataRestoreService.BookmarksDesktopFolder), "*.html").Any());
        Assert.Equal("pst", File.ReadAllText(Path.Combine(fresh.LocalAppData, "Microsoft", "Outlook", "email.pst")));
    }

    [Fact]
    public async Task Restore_SameFileAlreadyThere_SkipsIt()
    {
        var old = CreateOldComputer();
        var target = Path.Combine(_root, "backup");
        var sources = UserDataScanner.Find(old).Where(static s => s.Id == "folder.desktop").ToList();
        var manifest = await UserDataBackupService.BackupAsync(sources, target, "PC", "u", DateTime.UtcNow, null, CancellationToken.None);

        var results = await UserDataRestoreService.RestoreAsync(target, manifest, ["folder.desktop"], old, static _ => false, null, CancellationToken.None);

        Assert.Contains("1 já estavam aqui", results.Single().Message, StringComparison.Ordinal);
        Assert.Single(Directory.EnumerateFiles(old.Folder("folder.desktop")!));
    }

    [Fact]
    public async Task Restore_BrowserOpen_DoesNotTouchProfile()
    {
        var old = CreateOldComputer();
        var target = Path.Combine(_root, "backup");
        var sources = UserDataScanner.Find(old).Where(static s => s.Id == "bookmarks.chrome.Default").ToList();
        var manifest = await UserDataBackupService.BackupAsync(sources, target, "PC", "u", DateTime.UtcNow, null, CancellationToken.None);
        var fresh = CreateUser("novo");
        var profile = Path.Combine(fresh.LocalAppData, "Google", "Chrome", "User Data", "Default");
        Directory.CreateDirectory(profile);

        var result = (await UserDataRestoreService.RestoreAsync(target, manifest, ["bookmarks.chrome.Default"], fresh, static name => name == "chrome", null, CancellationToken.None)).Single();

        Assert.Equal("warn", result.Kind);
        Assert.False(File.Exists(Path.Combine(profile, "Bookmarks")));
    }

    [Fact]
    public async Task Backup_TargetInsideBackedUpFolder_Throws()
    {
        var old = CreateOldComputer();
        var sources = UserDataScanner.Find(old).Where(static s => s.Id == "folder.documents").ToList();

        await Assert.ThrowsAsync<ArgumentException>(() => UserDataBackupService.BackupAsync(sources,
            Path.Combine(old.Folder("folder.documents")!, "Backup"), "PC", "u", DateTime.UtcNow, null, CancellationToken.None));
    }

    [Fact]
    public void FirefoxDefaultProfile_InstallSection_Wins()
    {
        var root = Path.Combine(_root, "ff");
        Directory.CreateDirectory(Path.Combine(root, "Profiles", "a.default"));
        Directory.CreateDirectory(Path.Combine(root, "Profiles", "b.default-release"));
        Write(Path.Combine(root, "profiles.ini"), """
            [Profile1]
            Name=default
            IsRelative=1
            Path=Profiles/a.default
            Default=1

            [Profile0]
            Name=default-release
            IsRelative=1
            Path=Profiles/b.default-release

            [Install308046B0AF4A39CB]
            Default=Profiles/b.default-release
            Locked=1
            """);

        Assert.Equal(Path.Combine(root, "Profiles", "b.default-release"), UserDataRestoreService.FirefoxDefaultProfile(root));
    }
}
