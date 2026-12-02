namespace WinForge.Core.Features;

/// <summary>
/// Escolha tipada de um recurso. <see cref="Preserve"/> é o padrão e nunca aplica alteração.
/// Não confundir "desmarcado" (Preserve) com reversão explícita (Disable).
/// </summary>
public enum ChoiceMode
{
    Preserve = 0,
    Enable,
    Disable,
    Custom,
}
