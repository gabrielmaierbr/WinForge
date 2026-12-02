namespace WinForge.Application.Projects;

/// <summary>Arquivo de projeto inválido, corrompido ou de versão não suportada.</summary>
public sealed class ProjectFileException : Exception
{
    public ProjectFileException()
    {
    }

    public ProjectFileException(string message)
        : base(message)
    {
    }

    public ProjectFileException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
