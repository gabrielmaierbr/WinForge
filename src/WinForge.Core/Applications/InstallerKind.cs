namespace WinForge.Core.Applications;

public enum InstallerKind
{
    Msi,
    Exe,

    /// <summary>Pacote MSIX/APPX: provisionado para todos os usuários e registrado para o usuário conectado.</summary>
    Msix,

    /// <summary>Programa portátil (sem instalador): copiado para Arquivos de Programas com atalho na Área de Trabalho.</summary>
    Portable,
}

/// <summary>Tipo do instalador pela extensão do arquivo.</summary>
public static class InstallerFiles
{
    private static readonly string[] MsixExtensions = [".msix", ".appx", ".msixbundle", ".appxbundle"];

    public static bool IsInstaller(string path) => Path.GetExtension(path).ToUpperInvariant() is ".EXE" or ".MSI" || IsMsix(path);

    public static bool IsMsix(string path) => MsixExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    public static InstallerKind KindOf(string path) =>
        Path.GetExtension(path).Equals(".msi", StringComparison.OrdinalIgnoreCase) ? InstallerKind.Msi
        : IsMsix(path) ? InstallerKind.Msix
        : InstallerKind.Exe;
}
