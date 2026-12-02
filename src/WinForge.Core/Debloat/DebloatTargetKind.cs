namespace WinForge.Core.Debloat;

public enum DebloatTargetKind
{
    /// <summary>Pacote AppX/MSIX provisionado, comparado pelo nome exato.</summary>
    AppxPackage,

    /// <summary>Capability (Recurso sob demanda), comparada por prefixo exato do nome.</summary>
    Capability,

    /// <summary>Recurso opcional do Windows, desativado pelo nome exato.</summary>
    OptionalFeature,

    /// <summary>Instalação de OneDrive para novos perfis (entrada Run do perfil padrão).</summary>
    OneDriveSetup,
}
