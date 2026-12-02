namespace WinForge.Core.Accounts;

/// <summary>
/// Como as contas são criadas durante a instalação (docs/01 §4.4.3, ADR-0011).
/// </summary>
public enum AccountCreationMode
{
    /// <summary>Padrão: o Windows conduz o OOBE sem alterações. Nenhuma senha na ISO.</summary>
    Interactive = 0,

    /// <summary>Até 5 contas locais definidas no Studio. Senhas vão ocultadas na ISO.</summary>
    Predefined,

    /// <summary>Usuário cria conta local offline no OOBE. Nenhuma senha na ISO.</summary>
    OfflineInteractive,
}
