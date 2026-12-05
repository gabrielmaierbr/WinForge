using System.IO.Compression;

namespace WinForge.Application.Installers;

/// <summary>
/// Pacote zip do winget (ex.: Spicetify): extraído ao lado do download, numa pasta que vai inteira para a ISO.
/// <c>ExtractToDirectory</c> recusa entradas que saiam da pasta de destino.
/// </summary>
public static class ZipPackage
{
    public const string FolderName = "extracted";

    /// <summary>Devolve o executável escolhido e a pasta extraída.</summary>
    public static (string MainFile, string PackageFolder) Extract(string zipPath, string executable)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(zipPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(executable);
        var folder = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(zipPath))!, FolderName);
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }

        ZipFile.ExtractToDirectory(zipPath, folder);
        var main = Directory.EnumerateFiles(folder, executable, SearchOption.AllDirectories)
            .OrderBy(static f => f.Length)
            .FirstOrDefault()
            ?? throw new InvalidOperationException($"{executable} não encontrado dentro de {Path.GetFileName(zipPath)}.");
        return (main, folder);
    }
}
