namespace WinForge.Core.Applications;

public enum PackageSource
{
    /// <summary>Instalador da pasta escolhida pelo usuário.</summary>
    LocalFolder,

    /// <summary>Baixado pela biblioteca (winget download) no PC do técnico.</summary>
    Library,
}
