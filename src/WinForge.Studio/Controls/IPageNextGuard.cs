namespace WinForge.Studio.Controls;

/// <summary>
/// ViewModel que faz algo antes de sair pela "Próxima etapa" (ex.: Aplicativos baixa os marcados).
/// O <see cref="PageShell"/> só avança quando o retorno é <c>true</c>.
/// </summary>
public interface IPageNextGuard
{
    Task<bool> BeforeNextAsync();
}
