namespace WinForge.Deployment.Staging;

/// <summary>
/// Copia a mídia montada (somente leitura) para a pasta de trabalho, inclusive arquivos ocultos,
/// sem seguir pontos de nova análise. Progresso em bytes; cancelável.
/// </summary>
public static class MediaStager
{
    private const int BufferSize = 4 * 1024 * 1024;

    public static long MeasureBytes(string sourceRoot) =>
        Files(sourceRoot).Sum(static f => f.Length);

    public static async Task CopyAsync(string sourceRoot, string targetRoot, IProgress<long>? bytesCopied, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceRoot);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetRoot);
        var source = new DirectoryInfo(sourceRoot);
        long total = 0;
        var buffer = new byte[BufferSize];

        foreach (var file in Files(sourceRoot))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var relative = Path.GetRelativePath(source.FullName, file.FullName);
            var target = Path.Combine(targetRoot, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);

            await using (var input = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.Read, 1, FileOptions.SequentialScan | FileOptions.Asynchronous))
            await using (var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.Asynchronous))
            {
                int read;
                while ((read = await input.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                    total += read;
                    bytesCopied?.Report(total);
                }
            }

            // Arquivos vindos da ISO chegam somente leitura; a cópia de trabalho precisa ser editável e apagável.
            File.SetAttributes(target, FileAttributes.Normal);
        }
    }

    private static IEnumerable<FileInfo> Files(string root) =>
        new DirectoryInfo(root).EnumerateFiles("*", new EnumerationOptions
        {
            RecurseSubdirectories = true,
            AttributesToSkip = FileAttributes.ReparsePoint,
            IgnoreInaccessible = false,
        });
}
