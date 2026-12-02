namespace WinForge.Core.Deployment;

/// <summary>
/// Fase da instalação no Setup Center: runtimes primeiro, depois a oferta de drivers,
/// depois os programas da biblioteca e, por último, os instaladores da pasta do usuário.
/// </summary>
public enum InstallStage
{
    Runtime = 0,
    Program = 1,
    UserFolder = 2,
}
