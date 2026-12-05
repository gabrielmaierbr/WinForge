using System.Text.Json;
using System.Text.Json.Serialization;
using WinForge.Core.Text;

namespace WinForge.Core.Maintenance;

/// <summary>
/// Rodadas do Windows Update do Setup Center, gravadas em disco para continuar depois do reinício.
/// <see cref="AutoReboot"/> desligado por padrão: o técnico confirma cada reinício.
/// </summary>
public sealed record UpdateRunState(int Round, int InstalledTotal, int FailedTotal, DateTime StartedUtc, bool AutoReboot)
{
    public static UpdateRunState Start(DateTime utc, bool autoReboot) => new(0, 0, 0, utc, autoReboot);
}

/// <summary>O que fazer depois de uma rodada.</summary>
public enum UpdateNext
{
    /// <summary>Nada pendente e sem reinício: terminou.</summary>
    Done,

    /// <summary>Instalou algo e não pediu reinício: procurar de novo (atualizações dependentes aparecem depois).</summary>
    SearchAgain,

    /// <summary>O Windows pede reinício para concluir; depois dele, continua.</summary>
    Reboot,

    /// <summary>Limite de rodadas ou nada progrediu (só falhas): para e mostra o motivo.</summary>
    Stop,
}

public static class UpdateRunRules
{
    /// <summary>Limite de segurança: evita um ciclo infinito de reinícios.</summary>
    public const int MaxRounds = 8;

    public static readonly JsonSerializerOptions Json = new() { WriteIndented = true, DefaultIgnoreCondition = JsonIgnoreCondition.Never };

    /// <summary>Estado depois de uma rodada com <paramref name="installed"/> sucessos e <paramref name="failed"/> falhas.</summary>
    public static UpdateRunState After(UpdateRunState state, int installed, int failed)
    {
        ArgumentNullException.ThrowIfNull(state);
        return state with { Round = state.Round + 1, InstalledTotal = state.InstalledTotal + installed, FailedTotal = state.FailedTotal + failed };
    }

    /// <summary>
    /// Decide a próxima etapa. <paramref name="found"/>: atualizações encontradas na rodada que acabou;
    /// <paramref name="state"/> já inclui a rodada (ver <see cref="After"/>).
    /// </summary>
    public static UpdateNext Next(UpdateRunState state, int found, int installed, int failed, bool rebootRequired)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (rebootRequired)
        {
            return state.Round >= MaxRounds ? UpdateNext.Stop : UpdateNext.Reboot;
        }

        if (found == 0)
        {
            return UpdateNext.Done;
        }

        if (installed == 0 && failed > 0)
        {
            return UpdateNext.Stop;
        }

        return state.Round >= MaxRounds ? UpdateNext.Stop : UpdateNext.SearchAgain;
    }

    public static string Describe(UpdateNext next, UpdateRunState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return next switch
        {
            UpdateNext.Done => state.InstalledTotal == 0
                ? "O Windows está atualizado"
                : "Concluído: " + Plural.Count(state.InstalledTotal, "atualização instalada", "atualizações instaladas") + " em " + Plural.Count(state.Round, "rodada", "rodadas") + (state.FailedTotal > 0 ? $", {state.FailedTotal} com falha" : string.Empty),
            UpdateNext.SearchAgain => $"Rodada {state.Round} concluída. Procurando de novo…",
            UpdateNext.Reboot => $"Rodada {state.Round} concluída. O Windows precisa reiniciar para continuar",
            _ => state.Round >= MaxRounds
                ? $"Parado após {MaxRounds} rodadas. Abra o Windows Update para ver o que falta"
                : "Parado: as atualizações restantes falharam. Abra o Windows Update para ver o motivo",
        };
    }

    public static string Serialize(UpdateRunState state) => JsonSerializer.Serialize(state, Json);

    /// <summary>Estado salvo, ou nulo se o arquivo estiver ausente, corrompido ou tiver valores impossíveis.</summary>
    public static UpdateRunState? Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            var state = JsonSerializer.Deserialize<UpdateRunState>(json, Json);
            return state is { Round: >= 0 and <= MaxRounds + 1, InstalledTotal: >= 0, FailedTotal: >= 0 } ? state : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
