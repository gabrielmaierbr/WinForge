using System.Text.Json;
using WinForge.Core.Contracts;
using WinForge.Core.Deployment;

namespace WinForge.Application.Deployment;

/// <summary>Estado em JSON gravado de forma atômica (temporário + substituição), com cópia de segurança.</summary>
public sealed class AtomicDeploymentStateStore(string path) : IDeploymentStateStore
{
    public string Path { get; } = System.IO.Path.GetFullPath(path);

    public async Task<DeploymentState?> LoadAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(Path))
        {
            return null;
        }

        var json = await File.ReadAllTextAsync(Path, cancellationToken).ConfigureAwait(false);
        try
        {
            var state = JsonSerializer.Deserialize<DeploymentState>(json, DeploymentJson.Options);
            return state?.SchemaVersion == DeploymentState.CurrentSchemaVersion
                ? state
                : throw new InvalidDataException("Versão de state.json não suportada.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("state.json corrompido. A fila não será reiniciada automaticamente.", ex);
        }
    }

    public async Task SaveAsync(DeploymentState state, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(state);
        var dir = System.IO.Path.GetDirectoryName(Path)!;
        Directory.CreateDirectory(dir);
        var temp = System.IO.Path.Combine(dir, $".state.{Guid.NewGuid():N}.tmp");
        await using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
        {
            await JsonSerializer.SerializeAsync(stream, state, DeploymentJson.Options, cancellationToken).ConfigureAwait(false);
        }

        if (File.Exists(Path))
        {
            File.Replace(temp, Path, Path + ".bak", ignoreMetadataErrors: true);
        }
        else
        {
            File.Move(temp, Path);
        }
    }
}
