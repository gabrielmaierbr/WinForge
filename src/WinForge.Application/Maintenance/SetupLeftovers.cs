namespace WinForge.Application.Maintenance;

/// <summary>Sobra da instalação: arquivo ou pasta e tamanho atual.</summary>
public sealed record SetupLeftover(string Path, bool IsFolder, long Bytes);

/// <summary>
/// Sobras da instalação do Windows que podem sair antes da entrega: as cópias do arquivo de resposta
/// (com senhas apenas ocultadas, nunca criptografadas), scripts de terceiros em <c>Setup\Scripts</c> e a
/// instalação anterior (<c>Windows.old</c>). Os logs da instalação (Panther\*.log) e a pasta do WinForge ficam.
/// </summary>
public static class SetupLeftovers
{
    /// <summary>Arquivos de resposta e scripts de instalação (relativos à pasta do Windows).</summary>
    public static IReadOnlyList<string> AnswerFileCandidates(string windowsFolder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(windowsFolder);
        return
        [
            Path.Combine(windowsFolder, "Panther", "unattend.xml"),
            Path.Combine(windowsFolder, "Panther", "unattend-original.xml"),
            Path.Combine(windowsFolder, "Panther", "Unattend", "unattend.xml"),
            Path.Combine(windowsFolder, "System32", "Sysprep", "unattend.xml"),
            Path.Combine(windowsFolder, "Setup", "Scripts"),
        ];
    }

    public static string PreviousWindows(string systemDrive)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(systemDrive);
        var root = systemDrive.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return Path.Combine(root, "Windows.old");
    }

    /// <summary>Só o que existe, com o tamanho (pastas somam os arquivos acessíveis).</summary>
    public static IReadOnlyList<SetupLeftover> Find(IEnumerable<string> candidates)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        var list = new List<SetupLeftover>();
        foreach (var path in candidates)
        {
            if (File.Exists(path))
            {
                list.Add(new SetupLeftover(path, false, new FileInfo(path).Length));
            }
            else if (Directory.Exists(path))
            {
                list.Add(new SetupLeftover(path, true, FolderSize(path)));
            }
        }

        return list;
    }

    private static long FolderSize(string folder)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
        try
        {
            return new DirectoryInfo(folder).EnumerateFiles("*", options).Sum(static f => f.Length);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return 0;
        }
    }
}
