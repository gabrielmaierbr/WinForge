namespace WinForge.Application.UserData;

/// <summary>Arquivo a copiar: caminho completo, caminho relativo à pasta de origem e tamanho.</summary>
public sealed record UserDataFile(string FullPath, string RelativePath, long Length);

/// <summary>
/// Percorre pastas do usuário com segurança: não entra em atalhos de pasta (junções como "Meus Vídeos" dentro de
/// Documentos), não baixa arquivos que estão só na nuvem (OneDrive) e segue em frente em pastas sem permissão.
/// </summary>
public static class UserDataFiles
{
    // Offline | RecallOnOpen | RecallOnDataAccess: arquivo só na nuvem; ler faria o OneDrive baixá-lo.
    private const FileAttributes CloudOnly = FileAttributes.Offline | (FileAttributes)0x40000 | (FileAttributes)0x400000;

    public static (List<UserDataFile> Files, List<string> Skipped) Enumerate(string root, CancellationToken cancellationToken)
    {
        var files = new List<UserDataFile>();
        var skipped = new List<string>();
        var pending = new Stack<DirectoryInfo>();
        pending.Push(new DirectoryInfo(root));
        while (pending.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var directory = pending.Pop();
            FileSystemInfo[] entries;
            try
            {
                entries = directory.GetFileSystemInfos();
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
            {
                skipped.Add($"{directory.FullName} (pasta sem acesso)");
                continue;
            }

            foreach (var entry in entries)
            {
                if (entry.Attributes.HasFlag(FileAttributes.ReparsePoint) && entry is DirectoryInfo)
                {
                    continue;
                }

                if (entry is DirectoryInfo sub)
                {
                    pending.Push(sub);
                }
                else if (entry is FileInfo file)
                {
                    if ((file.Attributes & CloudOnly) != 0)
                    {
                        skipped.Add($"{file.FullName} (só na nuvem)");
                        continue;
                    }

                    files.Add(new UserDataFile(file.FullName, Path.GetRelativePath(root, file.FullName), file.Length));
                }
            }
        }

        return (files, skipped);
    }

    /// <summary>Copia um arquivo aberto por outro programa quando possível (leitura compartilhada) e mantém a data.</summary>
    public static async Task CopyAsync(string source, string target, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        await using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16, useAsync: true))
        await using (var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1 << 16, useAsync: true))
        {
            await input.CopyToAsync(output, cancellationToken).ConfigureAwait(false);
        }

        File.SetLastWriteTimeUtc(target, File.GetLastWriteTimeUtc(source));
    }

    /// <summary>A pasta <paramref name="path"/> é <paramref name="folder"/> ou fica dentro dela.</summary>
    public static bool IsInside(string path, string folder)
    {
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)) + Path.DirectorySeparatorChar;
        var parent = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + Path.DirectorySeparatorChar;
        return full.StartsWith(parent, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>O próprio caminho se ainda não existe; senão um nome livre ao lado.</summary>
    public static string FreeNameIfExists(string path) => File.Exists(path) ? FreeName(path) : path;

    /// <summary>Nome livre ao lado de um arquivo existente: <c>foto (backup).jpg</c>, <c>foto (backup 2).jpg</c>…</summary>
    public static string FreeName(string path)
    {
        var folder = Path.GetDirectoryName(path)!;
        var name = Path.GetFileNameWithoutExtension(path);
        var extension = Path.GetExtension(path);
        for (var n = 1; ; n++)
        {
            var candidate = Path.Combine(folder, n == 1 ? $"{name} (backup){extension}" : $"{name} (backup {n}){extension}");
            if (!File.Exists(candidate))
            {
                return candidate;
            }
        }
    }
}
