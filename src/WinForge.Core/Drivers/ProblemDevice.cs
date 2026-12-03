namespace WinForge.Core.Drivers;

/// <summary>Dispositivo com problema no Gerenciador de Dispositivos (Win32_PnPEntity.ConfigManagerErrorCode ≠ 0).</summary>
public sealed record ProblemDevice(string Name, string ClassName, int ErrorCode, IReadOnlyList<string> HardwareIds)
{
    /// <summary>Código 28: nenhum driver instalado.</summary>
    public bool MissingDriver => ErrorCode == 28;

    public string ProblemText => ErrorCode switch
    {
        28 => "Sem driver",
        1 => "Configuração incorreta",
        3 => "Driver corrompido ou sem memória",
        10 => "Não pode ser iniciado",
        12 => "Sem recursos livres",
        14 => "Reinicie para funcionar",
        18 => "Reinstale o driver",
        19 => "Configuração do registro danificada",
        31 => "Driver não carregou",
        37 => "Driver falhou ao iniciar",
        39 => "Driver ausente ou corrompido",
        43 => "O dispositivo relatou problema",
        52 => "Driver sem assinatura válida",
        _ => $"Problema (código {ErrorCode})",
    };

    /// <summary>Códigos ignorados: 22 = desativado pelo usuário; 45 = desconectado.</summary>
    public static bool IsRelevant(int errorCode) => errorCode is not (0 or 22 or 45);
}

public enum RestorePointOutcome
{
    Created,

    /// <summary>O Windows não cria outro dentro de 24 h do último; já existe um recente.</summary>
    Recent,

    /// <summary>Proteção do sistema desligada ou erro.</summary>
    Failed,
}

public sealed record RestorePointResult(RestorePointOutcome Outcome, string? Message);
