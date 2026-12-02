namespace WinForge.Core.Project;

public enum ComputerNameMode
{
    /// <summary>Não altera o XML (mantém o importado ou o comportamento do Windows).</summary>
    Preserve = 0,

    /// <summary>Nome aleatório gerado pelo Windows (ex.: DESKTOP-ZFAH8Z2).</summary>
    Random,

    /// <summary>Nome informado pelo usuário.</summary>
    Manual,
}
