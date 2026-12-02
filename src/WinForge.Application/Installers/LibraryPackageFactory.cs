using WinForge.Core.Applications;

namespace WinForge.Application.Installers;

/// <summary>
/// Converte um download da biblioteca em pacote da fila. Argumentos silenciosos vêm do
/// manifesto; sem eles, usa os padrões conhecidos do tipo de instalador; tipos sem
/// instalação silenciosa conhecida ficam Interativos.
/// </summary>
public static class LibraryPackageFactory
{
    private static readonly HashSet<string> Unsupported = new(StringComparer.OrdinalIgnoreCase)
    {
        "zip", "portable", "pwa",
    };

    public static bool IsSupported(string? installerType) => installerType is null || !Unsupported.Contains(installerType);

    public static InstallerPackage Create(
        LibraryApp app,
        string wingetId,
        WingetManifestInfo manifest,
        string installerPath,
        long sizeBytes,
        string? signer,
        ISet<string> takenIds,
        string? packageFolder = null)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(manifest);
        var type = manifest.InstallerType;
        var isMsi = type is "msi" or "wix" || installerPath.EndsWith(".msi", StringComparison.OrdinalIgnoreCase);
        var isMsix = type is "msix" or "appx" || InstallerFiles.IsMsix(installerPath);

        IReadOnlyList<string> args;
        InstallMode mode;
        if (isMsix)
        {
            args = [];
            mode = InstallMode.Silent;
        }
        else if (isMsi)
        {
            args = ArgumentLine.Split(manifest.Custom);
            mode = InstallMode.Silent;
        }
        else
        {
            var silent = manifest.Silent ?? manifest.SilentWithProgress ?? DefaultSilent(type);
            if (silent is null)
            {
                args = ArgumentLine.Split(manifest.Custom);
                mode = args.Count > 0 ? InstallMode.Custom : InstallMode.Interactive;
            }
            else
            {
                args = [.. ArgumentLine.Split(silent), .. ArgumentLine.Split(manifest.Custom)];
                mode = InstallMode.Silent;
            }
        }

        // Item com vários pacotes (ex.: Visual C++ Pack): cada linha usa o nome do próprio pacote.
        var baseName = app.WingetIds.Count > 1 ? manifest.PackageName ?? wingetId : app.Name;
        var name = manifest.PackageVersion is null ? baseName : $"{baseName} {manifest.PackageVersion}";
        return new InstallerPackage(
            Id: PackageId.FromName(wingetId, takenIds),
            Name: name,
            Source: PackageSource.Library,
            Kind: isMsix ? InstallerKind.Msix : isMsi ? InstallerKind.Msi : InstallerKind.Exe,
            MainFile: installerPath,
            PackageFolder: isMsix ? packageFolder : null,
            SizeBytes: sizeBytes,
            Mode: mode,
            Arguments: args,
            Include: true,
            RequiresNetwork: app.RequiresNetwork,
            WingetId: wingetId,
            Signer: signer,
            RunAsUser: app.RunAsUser && !isMsi && !isMsix);
    }

    /// <summary>Pacote de um download direto já extraído (pasta inteira vai para a ISO).</summary>
    public static InstallerPackage CreateDirect(LibraryApp app, string mainFile, string packageFolder, long sizeBytes, string? signer, ISet<string> takenIds)
    {
        ArgumentNullException.ThrowIfNull(app);
        var direct = app.Direct ?? throw new ArgumentException("Item sem download direto.", nameof(app));
        return new InstallerPackage(
            Id: PackageId.FromName(app.Name, takenIds),
            Name: $"{app.Name} {direct.Version}",
            Source: PackageSource.Library,
            Kind: InstallerKind.Exe,
            MainFile: mainFile,
            PackageFolder: packageFolder,
            SizeBytes: sizeBytes,
            Mode: InstallMode.Silent,
            Arguments: direct.Arguments,
            Include: true,
            RequiresNetwork: app.RequiresNetwork,
            WingetId: DirectInstaller.SourceId(app.Id),
            Signer: signer,
            RunAsUser: app.RunAsUser);
    }

    /// <summary>Padrões de instalação silenciosa por tecnologia de instalador (os mesmos que o winget usa).</summary>
    public static string? DefaultSilent(string? installerType) => installerType switch
    {
        "nullsoft" => "/S",
        "inno" => "/SP- /VERYSILENT /SUPPRESSMSGBOXES /NORESTART",
        "burn" => "/quiet /norestart",
        _ => null,
    };
}
