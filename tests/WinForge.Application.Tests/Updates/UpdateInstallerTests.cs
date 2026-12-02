using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using WinForge.Application.Updates;

namespace WinForge.Application.Tests.Updates;

public sealed class UpdateInstallerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "wf-upd-" + Guid.NewGuid().ToString("N"));

    private string App => Path.Combine(_root, "app");

    public UpdateInstallerTests()
    {
        Write(Path.Combine(App, "WinForge Studio.exe"), "studio-v1");
        Write(Path.Combine(App, "Ferramentas", "WinForge SetupCenter.exe"), "setup-v1");
        Write(Path.Combine(App, "projeto.winforge.json"), "meu projeto");
    }

    [Fact]
    public void Install_TrocaArquivosEGuardaOld()
    {
        var zip = MakeZip(("WinForge Studio.exe", "studio-v2"), (@"Ferramentas\WinForge SetupCenter.exe", "setup-v2"), (@"Ferramentas\WinForge Drivers.exe", "drivers-v2"));

        var installed = UpdateInstaller.Install(zip, App);

        Assert.Equal(3, installed.Count);
        Assert.Equal("studio-v2", File.ReadAllText(Path.Combine(App, "WinForge Studio.exe")));
        Assert.Equal("studio-v1", File.ReadAllText(Path.Combine(App, "WinForge Studio.exe.old")));
        Assert.Equal("drivers-v2", File.ReadAllText(Path.Combine(App, "Ferramentas", "WinForge Drivers.exe")));
        Assert.Equal("meu projeto", File.ReadAllText(Path.Combine(App, "projeto.winforge.json")));
    }

    [Fact]
    public void Install_FalhaNoMeio_DesfazTudo()
    {
        var zip = MakeZip(("WinForge Studio.exe", "studio-v2"), (@"Ferramentas\WinForge SetupCenter.exe", "setup-v2"));
        var setup = Path.Combine(App, "Ferramentas", "WinForge SetupCenter.exe");
        // Um .old preso (aberto sem compartilhamento) impede a troca do segundo arquivo.
        Write(setup + UpdateInstaller.OldSuffix, "preso");
        using (new FileStream(setup + UpdateInstaller.OldSuffix, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.ThrowsAny<IOException>(() => UpdateInstaller.Install(zip, App));
        }

        Assert.Equal("studio-v1", File.ReadAllText(Path.Combine(App, "WinForge Studio.exe")));
        Assert.Equal("setup-v1", File.ReadAllText(setup));
        Assert.False(File.Exists(Path.Combine(App, "WinForge Studio.exe.old")));
    }

    [Fact]
    public void Install_ZipSemExecutaveis_Recusa()
    {
        var zip = MakeZip(("leia.txt", "x"));
        Assert.Throws<InvalidDataException>(() => UpdateInstaller.Install(zip, App));
        Assert.Equal("studio-v1", File.ReadAllText(Path.Combine(App, "WinForge Studio.exe")));
    }

    [Fact]
    public void CleanupOld_ApagaSoOsOld()
    {
        Write(Path.Combine(App, "WinForge Studio.exe.old"), "v1");
        Write(Path.Combine(App, "Ferramentas", "WinForge SetupCenter.exe.old"), "v1");

        Assert.Equal(2, UpdateInstaller.CleanupOld(App));
        Assert.True(File.Exists(Path.Combine(App, "WinForge Studio.exe")));
    }

    [Fact]
    public async Task Download_ShaConfere_Grava()
    {
        var bytes = "conteudo do zip"u8.ToArray();
        var target = Path.Combine(_root, "dl", "a.zip");
        var update = Update(Convert.ToHexString(SHA256.HashData(bytes)));
        using var http = new HttpClient(new Bytes(bytes));

        await UpdateInstaller.DownloadAsync(http, update, target, null, CancellationToken.None);

        Assert.Equal(bytes, await File.ReadAllBytesAsync(target));
    }

    [Fact]
    public async Task Download_ShaDiferente_ApagaERecusa()
    {
        var target = Path.Combine(_root, "dl", "b.zip");
        using var http = new HttpClient(new Bytes("adulterado"u8.ToArray()));

        await Assert.ThrowsAsync<InvalidDataException>(() => UpdateInstaller.DownloadAsync(http, Update(new string('A', 64)), target, null, CancellationToken.None));
        Assert.False(File.Exists(target));
    }

    [Fact]
    public void Parse_DigestDoAsset_ViraSha()
    {
        const string json = """
            {"tag_name":"v1.0.1","html_url":"https://github.com/gabrielmaierbr/WinForge/releases/tag/v1.0.1",
             "assets":[{"browser_download_url":"https://github.com/gabrielmaierbr/WinForge/releases/download/v1.0.1/WinForge-1.0.1-win-x64.zip",
                        "size":123,"digest":"sha256:3fa6ef866a36d77df4bdb15bb1e9ec1c3b8e83cc93b6356d18a76f1d455be323"}]}
            """;
        var info = UpdateChecker.Parse(json)!;
        Assert.Equal("3FA6EF866A36D77DF4BDB15BB1E9EC1C3B8E83CC93B6356D18A76F1D455BE323", info.DownloadSha256);
        Assert.Equal(123, info.DownloadSize);
    }

    [Fact]
    public void Parse_SemDigest_UsaShaDasNotas()
    {
        const string json = """
            {"tag_name":"v1.0.1","body":"SHA-256 do zip: `3FA6EF866A36D77DF4BDB15BB1E9EC1C3B8E83CC93B6356D18A76F1D455BE323`",
             "assets":[{"browser_download_url":"https://github.com/gabrielmaierbr/WinForge/releases/download/v1.0.1/x.zip"}]}
            """;
        Assert.StartsWith("3FA6EF86", UpdateChecker.Parse(json)!.DownloadSha256, StringComparison.Ordinal);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private static UpdateInfo Update(string sha) =>
        new(new Version(1, 0, 1), "v1.0.1", "https://github.com/x", "https://github.com/x/a.zip", null, null, sha, null);

    private string MakeZip(params (string Path, string Content)[] files)
    {
        var src = Path.Combine(_root, "zipsrc-" + Guid.NewGuid().ToString("N"));
        foreach (var (path, content) in files)
        {
            Write(Path.Combine(src, path), content);
        }

        var zip = Path.Combine(_root, Guid.NewGuid().ToString("N") + ".zip");
        ZipFile.CreateFromDirectory(src, zip);
        return zip;
    }

    private static void Write(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    private sealed class Bytes(byte[] data) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(data) });
    }
}
