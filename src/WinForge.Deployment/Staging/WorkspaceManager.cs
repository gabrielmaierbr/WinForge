namespace WinForge.Deployment.Staging;

/// <summary>
/// Pasta de trabalho exclusiva com marcador de propriedade. Só pastas com o marcador
/// são apagadas (nunca um caminho arbitrário).
/// </summary>
public static class WorkspaceManager
{
    public const string MarkerFile = ".winforge-workspace";

    public static string Create(string parentDirectory, Guid operationId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(parentDirectory);
        var path = Path.Combine(Path.GetFullPath(parentDirectory), $".winforge-build-{operationId:N}");
        Directory.CreateDirectory(path);
        File.WriteAllText(Path.Combine(path, MarkerFile), operationId.ToString());
        return path;
    }

    public static bool IsOwned(string path) => File.Exists(Path.Combine(path, MarkerFile));

    /// <summary>Apaga a pasta se tiver o marcador; remove atributos somente leitura antes.</summary>
    public static void DeleteIfOwned(string path)
    {
        if (!Directory.Exists(path) || !IsOwned(path))
        {
            return;
        }

        foreach (var file in Directory.EnumerateFiles(path, "*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0 }))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(path, recursive: true);
    }
}
