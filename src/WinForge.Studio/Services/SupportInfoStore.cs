using System.IO;
using System.Text.Json;

namespace WinForge.Studio.Services;

/// <summary>Informações OEM guardadas para o próximo projeto (não são segredo).</summary>
public sealed record SupportInfoDefaults(string? Manufacturer, string? Phone, string? Hours, string? Url);

/// <summary>Configuração do técnico em <c>%LOCALAPPDATA%\WinForge\assistencia.json</c>.</summary>
public static class SupportInfoStore
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };

    private static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinForge");

    private static string FilePath => Path.Combine(Folder, "assistencia.json");

    public static SupportInfoDefaults? Load()
    {
        try
        {
            return File.Exists(FilePath) ? JsonSerializer.Deserialize<SupportInfoDefaults>(File.ReadAllText(FilePath), Json) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    public static void Save(SupportInfoDefaults defaults)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(defaults, Json));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Sem a configuração salva, o projeto continua com os dados.
        }
    }
}
