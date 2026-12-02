using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using WinForge.Core.Deployment;

namespace WinForge.Application.Deployment;

/// <summary>Serialização dos arquivos de implantação (packages.json, state.json).</summary>
public static class DeploymentJson
{
    public static JsonSerializerOptions Options { get; } = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
        MaxDepth = 32,
    };

    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);

    public static PackagesManifest ReadManifest(string json)
    {
        var manifest = JsonSerializer.Deserialize<PackagesManifest>(json, Options)
            ?? throw new InvalidDataException("packages.json vazio.");
        if (manifest.SchemaVersion != PackagesManifest.CurrentSchemaVersion)
        {
            throw new InvalidDataException($"packages.json com versão {manifest.SchemaVersion} não suportada.");
        }

        return manifest;
    }

    public static string Hash(string json) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
}
