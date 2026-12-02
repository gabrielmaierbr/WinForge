namespace WinForge.Core.Security;

/// <summary>Sugestões de aplicativos e conteúdo (<c>content.suggestions</c>).</summary>
public enum SuggestionsMode
{
    Preserve = 0,

    /// <summary>Preferências do perfil + política DisableWindowsConsumerFeatures.</summary>
    Disable,

    /// <summary>Só as preferências do perfil; mantém "Gerenciar dispositivos móveis".</summary>
    DisableKeepMobileDevices,
}
