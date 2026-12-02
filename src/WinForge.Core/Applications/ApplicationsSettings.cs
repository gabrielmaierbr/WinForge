namespace WinForge.Core.Applications;

/// <summary>Aplicativos do projeto. A ordem da lista é a ordem da fila.</summary>
public sealed record ApplicationsSettings(string? InstallerFolder, IReadOnlyList<InstallerPackage> Packages)
{
    public static ApplicationsSettings None { get; } = new(null, []);

    public IEnumerable<InstallerPackage> Queue => Packages.Where(static p => p.Include);
}
