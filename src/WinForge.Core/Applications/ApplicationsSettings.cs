namespace WinForge.Core.Applications;

/// <summary>Aplicativos do projeto. A ordem da lista é a ordem da fila.</summary>
public sealed record ApplicationsSettings(string? InstallerFolder, IReadOnlyList<InstallerPackage> Packages)
{
    public static ApplicationsSettings None { get; } = new(null, []);

    public IEnumerable<InstallerPackage> Queue => Packages.Where(static p => p.Include);

    /// <summary>.NET Framework 3.5 instalado da própria mídia (sources\sxs) durante a instalação, sem download.</summary>
    public bool InstallNetFx3 { get; init; }
}
