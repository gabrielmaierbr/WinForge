namespace WinForge.Core.Deployment;

/// <summary>
/// Fase da instalação no Setup Center: runtimes primeiro, depois a oferta de drivers,
/// depois os programas da biblioteca, os instaladores da pasta do usuário e, por último, os patches
/// (Vencord, Equicord, Spicetify), que dependem de programas já instalados.
/// </summary>
public enum InstallStage
{
    Runtime = 0,
    Program = 1,
    UserFolder = 2,
    Patch = 3,
}
