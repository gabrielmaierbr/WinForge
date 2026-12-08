using System.IO;
using System.Text.Json;

namespace WinForge.SetupCenter.Services;

/// <summary>
/// Drivers do backup que ficaram para depois do reinício (<c>State\drivers-deferred.json</c>): enquanto o arquivo
/// existe, a tarefa de logon não é removida e o Setup Center tenta de novo ao entrar depois de reiniciar.
/// </summary>
public sealed record DeferredDrivers(string Folder, IReadOnlyList<string> Names, DateTime SavedUtc)
{
    public const string FileName = "drivers-deferred.json";

    public static void Save(string path, DeferredDrivers value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(value));
    }

    public static DeferredDrivers? Load(string path)
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<DeferredDrivers>(File.ReadAllText(path)) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message);
            return null;
        }
    }

    public static bool Exists(string? path) => path is not null && File.Exists(path);

    /// <summary>O computador foi ligado depois de <paramref name="savedUtc"/>.</summary>
    public static bool RebootedSince(DateTime savedUtc) =>
        DateTime.UtcNow - TimeSpan.FromMilliseconds(Environment.TickCount64) > savedUtc;
}
