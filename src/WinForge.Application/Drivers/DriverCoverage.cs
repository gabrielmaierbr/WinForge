using WinForge.Core.Drivers;

namespace WinForge.Application.Drivers;

/// <summary>
/// Diz se um backup tem driver para um dispositivo: procura os IDs de hardware do dispositivo nos
/// <c>.inf</c> do backup (somente leitura). Sem ID de hardware, não dá para afirmar.
/// </summary>
public static class DriverCoverage
{
    /// <summary>Texto (em maiúsculas) de todos os .inf do backup.</summary>
    public static async Task<string> ReadInfTextAsync(string backupRoot, CancellationToken cancellationToken)
    {
        var parts = new List<string>();
        if (!Directory.Exists(backupRoot))
        {
            return string.Empty;
        }

        foreach (var inf in Directory.EnumerateFiles(backupRoot, "*.inf",
                     new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint, MatchCasing = MatchCasing.CaseInsensitive }))
        {
            parts.Add((await File.ReadAllTextAsync(inf, cancellationToken).ConfigureAwait(false)).ToUpperInvariant());
        }

        return string.Join('\n', parts);
    }

    public static bool Covers(string infText, ProblemDevice device)
    {
        ArgumentNullException.ThrowIfNull(infText);
        ArgumentNullException.ThrowIfNull(device);
        return device.HardwareIds.Any(id => id.Length >= 8 && infText.Contains(id.ToUpperInvariant(), StringComparison.Ordinal));
    }
}
