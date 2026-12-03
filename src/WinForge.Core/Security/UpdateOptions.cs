namespace WinForge.Core.Security;

/// <summary>Como o Windows Update instala as atualizações. Desativar não é uma opção (ADR-0029).</summary>
public enum UpdatePolicy
{
    /// <summary>Não alterar (padrão do Windows).</summary>
    Preserve = 0,

    /// <summary>Atualizações de recursos adiadas por 365 dias; as de segurança continuam chegando. Pro ou superior.</summary>
    SecurityOnly,

    /// <summary>Apenas avisa; o usuário escolhe quando baixar e instalar (AUOptions = 2).</summary>
    NotifyOnly,
}

/// <summary>Otimização de Entrega (de onde o Windows baixa as atualizações).</summary>
public enum DeliveryOptimizationMode
{
    Preserve = 0,

    /// <summary>Somente PCs da rede local (DODownloadMode = 1).</summary>
    LocalNetwork,

    /// <summary>PCs da rede local e da internet (DODownloadMode = 3).</summary>
    LocalAndInternet,

    /// <summary>Somente dos servidores da Microsoft (DODownloadMode = 0).</summary>
    Disabled,
}
