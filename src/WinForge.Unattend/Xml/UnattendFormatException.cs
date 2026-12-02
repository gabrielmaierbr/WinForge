namespace WinForge.Unattend.Xml;

/// <summary>O conteúdo não é um arquivo de resposta válido ou foi recusado por segurança.</summary>
public sealed class UnattendFormatException : Exception
{
    public UnattendFormatException()
    {
    }

    public UnattendFormatException(string message)
        : base(message)
    {
    }

    public UnattendFormatException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
