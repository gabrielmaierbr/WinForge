namespace WinForge.Core.Features;

/// <summary>
/// Estado de suporte de um recurso para um alvo. Somente <see cref="Supported"/>
/// pode ser apresentado como suportado; deve derivar de testes em VM.
/// </summary>
public enum SupportStatus
{
    Unknown = 0,
    Supported,
    Experimental,
    Unsupported,
    NotPresent,
}
