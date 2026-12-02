namespace WinForge.Core.Debloat;

public enum DebloatTargetKind
{
    /// <summary>Pacote AppX/MSIX provisionado, comparado pelo nome exato.</summary>
    AppxPackage,

    /// <summary>Capability (Recurso sob demanda), comparada pelo nome antes do "~".</summary>
    Capability,

    /// <summary>Recurso opcional do Windows, desativado pelo nome exato.</summary>
    OptionalFeature,

    /// <summary>Instalação de OneDrive para novos perfis (entrada Run do perfil padrão).</summary>
    OneDriveSetup,

    /// <summary>Passo fixo extra que impede a volta do item (ex.: Teams, Outlook, Copilot). Identificador interno.</summary>
    Custom,
}
