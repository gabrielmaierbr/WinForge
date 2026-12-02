namespace WinForge.Core.Applications;

public enum InstallMode
{
    /// <summary>Abre o instalador normalmente; a fila espera terminar. Padrão para EXE desconhecido.</summary>
    Interactive,

    /// <summary>Sem janelas. MSI usa /qn /norestart; EXE exige argumentos conhecidos.</summary>
    Silent,

    /// <summary>Argumentos definidos pelo usuário (ex.: /configure config.xml).</summary>
    Custom,
}
