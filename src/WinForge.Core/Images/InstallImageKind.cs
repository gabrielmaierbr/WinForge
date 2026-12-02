namespace WinForge.Core.Images;

public enum InstallImageKind
{
    None = 0,
    Wim,
    Esd,

    /// <summary>WIM dividido (install.swm). Não suportado nesta versão.</summary>
    SplitWim,
}
