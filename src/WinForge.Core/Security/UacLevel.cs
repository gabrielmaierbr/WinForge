namespace WinForge.Core.Security;

/// <summary>
/// Nível do Controle de Conta de Usuário, como no controle deslizante do Windows. O UAC nunca é desligado
/// (EnableLUA continua 1); só muda quando e como o aviso aparece para administradores.
/// </summary>
public enum UacLevel
{
    Preserve = 0,

    /// <summary>Sempre notificar (também nas alterações de configurações do Windows), com a área de trabalho escurecida.</summary>
    AlwaysNotify,

    /// <summary>Padrão: notificar só quando apps tentarem alterar o computador, com a área de trabalho escurecida.</summary>
    Default,

    /// <summary>Notificar só quando apps tentarem alterar o computador, sem escurecer a área de trabalho.</summary>
    NoDimming,

    /// <summary>Nunca notificar (eleva sem perguntar).</summary>
    NeverNotify,
}
