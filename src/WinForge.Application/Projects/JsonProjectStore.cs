using System.Text.Json;
using System.Text.Json.Serialization;
using WinForge.Core.Project;

namespace WinForge.Application.Projects;

/// <summary>
/// Salva e carrega <c>project.winforge.json</c> (docs/06): UTF-8, <c>schemaVersion</c>
/// obrigatório, versões novas recusadas, gravação atômica. O modelo não contém senhas.
/// </summary>
public static class JsonProjectStore
{
    public const string FileExtension = ".winforge.json";

    public static JsonSerializerOptions Options { get; } = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
        ReadCommentHandling = JsonCommentHandling.Disallow,
        AllowTrailingCommas = false,
        MaxDepth = 32,
    };

    public static async Task SaveAsync(WinForgeProject project, string path, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var fullPath = Path.GetFullPath(path);
        var directory = Path.GetDirectoryName(fullPath)!;
        Directory.CreateDirectory(directory);
        var temp = Path.Combine(directory, $".{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");

        try
        {
            await using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                await JsonSerializer.SerializeAsync(stream, project, Options, cancellationToken).ConfigureAwait(false);
            }

            File.Move(temp, fullPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temp))
            {
                File.Delete(temp);
            }
        }
    }

    public static async Task<WinForgeProject> LoadAsync(string path, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        await using var stream = File.OpenRead(path);
        return await LoadAsync(stream, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Carrega de um fluxo já aberto (ex.: modelos prontos embutidos no programa).</summary>
    public static async Task<WinForgeProject> LoadAsync(Stream stream, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stream);
        JsonDocument json;
        try
        {
            json = await JsonDocument.ParseAsync(stream, new JsonDocumentOptions { MaxDepth = 32 }, cancellationToken).ConfigureAwait(false);
        }
        catch (JsonException ex)
        {
            throw new ProjectFileException("Arquivo de projeto corrompido ou inválido.", ex);
        }

        using (json)
        {
            if (json.RootElement.ValueKind != JsonValueKind.Object
                || !json.RootElement.TryGetProperty("schemaVersion", out var version)
                || version.ValueKind != JsonValueKind.Number)
            {
                throw new ProjectFileException("Arquivo de projeto sem 'schemaVersion'.");
            }

            var schema = version.GetInt32();
            if (schema > WinForgeProject.CurrentSchemaVersion)
            {
                throw new ProjectFileException(
                    $"Projeto criado por uma versão mais nova do WinForge (esquema {schema}). Atualize o programa.");
            }

            if (schema < 1)
            {
                throw new ProjectFileException($"Versão de esquema inválida: {schema}.");
            }

            try
            {
                return json.RootElement.Deserialize<WinForgeProject>(Options)
                    ?? throw new ProjectFileException("Arquivo de projeto vazio.");
            }
            catch (JsonException ex)
            {
                throw new ProjectFileException("Arquivo de projeto com campos inválidos.", ex);
            }
        }
    }
}
