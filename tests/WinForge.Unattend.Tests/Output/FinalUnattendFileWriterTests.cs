using System.Security.Cryptography;
using System.Xml.Linq;
using WinForge.Unattend.Output;

namespace WinForge.Unattend.Tests.Output;

public sealed class FinalUnattendFileWriterTests : IDisposable
{
    private static readonly XNamespace Ns = "urn:schemas-microsoft-com:unattend";
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "WinForgeTests", Guid.NewGuid().ToString("N"));

    private static XDocument Sample(string marker) =>
        new(new XElement(Ns + "unattend", new XComment(marker)));

    [Fact]
    public async Task WriteAsync_NewFile_IsReadOnlyAndHashMatches()
    {
        var path = Path.Combine(_dir, "autounattend.xml");

        var result = await FinalUnattendFileWriter.WriteAsync(Sample("a"), path, overwrite: false, CancellationToken.None);

        Assert.True(File.GetAttributes(path).HasFlag(FileAttributes.ReadOnly));
        var bytes = await File.ReadAllBytesAsync(path);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(bytes)), result.Sha256);
        Assert.Equal(bytes.LongLength, result.SizeBytes);
        Assert.NotEqual(0xEF, bytes[0]); // UTF-8 sem BOM
        Assert.Single(Directory.GetFiles(_dir)); // nenhum temporário sobrando
    }

    [Fact]
    public async Task WriteAsync_ExistingFileWithoutOverwrite_ThrowsAndKeepsOriginal()
    {
        var path = Path.Combine(_dir, "autounattend.xml");
        var first = await FinalUnattendFileWriter.WriteAsync(Sample("a"), path, overwrite: false, CancellationToken.None);

        await Assert.ThrowsAsync<IOException>(() =>
            FinalUnattendFileWriter.WriteAsync(Sample("b"), path, overwrite: false, CancellationToken.None));

        var bytes = await File.ReadAllBytesAsync(path);
        Assert.Equal(first.Sha256, Convert.ToHexString(SHA256.HashData(bytes)));
    }

    [Fact]
    public async Task WriteAsync_ExistingReadOnlyFileWithOverwrite_ReplacesAndStaysReadOnly()
    {
        var path = Path.Combine(_dir, "autounattend.xml");
        var first = await FinalUnattendFileWriter.WriteAsync(Sample("a"), path, overwrite: false, CancellationToken.None);

        var second = await FinalUnattendFileWriter.WriteAsync(Sample("b"), path, overwrite: true, CancellationToken.None);

        Assert.NotEqual(first.Sha256, second.Sha256);
        Assert.Contains("b", await File.ReadAllTextAsync(path), StringComparison.Ordinal);
        Assert.True(File.GetAttributes(path).HasFlag(FileAttributes.ReadOnly));
    }

    [Fact]
    public async Task WriteAsync_ReadOnlyFile_CannotBeOpenedForWriting()
    {
        var path = Path.Combine(_dir, "autounattend.xml");
        await FinalUnattendFileWriter.WriteAsync(Sample("a"), path, overwrite: false, CancellationToken.None);

        Assert.Throws<UnauthorizedAccessException>(() => File.WriteAllText(path, "alterado"));
    }

    public void Dispose()
    {
        if (!Directory.Exists(_dir))
        {
            return;
        }

        foreach (var file in Directory.GetFiles(_dir))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(_dir, recursive: true);
    }
}
