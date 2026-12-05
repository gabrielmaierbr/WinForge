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
        "zip", "pwa",
    };

    /// <summary>
    /// Portátil é aceito (copiado com atalho, ou executado com argumentos fixos quando é patch);
    /// zip só quando o item da biblioteca diz qual executável usar.
    /// </summary>
    public static bool IsSupported(string? installerType, LibraryApp? app = null) =>
        installerType is null
        || !Unsupported.Contains(installerType)
        || (string.Equals(installerType, "zip", StringComparison.OrdinalIgnoreCase) && app?.ZipExecutable is not null);

    public static bool IsPortable(string? installerType) => installerType is "portable" or "zip";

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
        var kind = isMsix ? InstallerKind.Msix : isMsi ? InstallerKind.Msi : InstallerKind.Exe;
        if (IsPortable(type) && !isMsi && !isMsix)
        {
            // Patch: roda o portátil com argumentos fixos. Sem argumentos: só copia e cria o atalho.
            kind = app.RunArguments is null ? InstallerKind.Portable : InstallerKind.Exe;
            args = app.RunArguments ?? [];
            mode = app.RunArguments is null ? InstallMode.Silent : InstallMode.Custom;
        }
        else if (isMsix)
        {
            args = [];
            mode = InstallMode.Silent;
        }
        else if (isMsi)
        {
            args = ArgumentLine.Split(manifest.Custom);
            mode = InstallMode.Silent;
        }
        else if (KnownSilent.TryGetValue(wingetId, out var known))
        {
            // Lista completa: o Custom do manifesto (/norestart) também não serve para o IExpress.
            args = ArgumentLine.Split(known);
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
            Kind: kind,
            MainFile: installerPath,
            PackageFolder: isMsix || IsPortable(type) ? packageFolder : null,
            SizeBytes: sizeBytes,
            Mode: mode,
            Arguments: args,
            Include: true,
            RequiresNetwork: app.RequiresNetwork,
            WingetId: wingetId,
            Signer: signer,
            RunAsUser: app.RunAsUser && kind == InstallerKind.Exe,
            Prepare: app.RunArguments is null ? null : app.Prepare);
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

    /// <summary>
    /// Pacotes cujo silent do manifesto não sobrevive à lista de argumentos: o Visual C++ 2005 (IExpress) usa
    /// <c>/C:"msiexec /i ""vcredist.msi"" /quiet</c>, com aspas dobradas que o ArgumentList reescreveria.
    /// <c>/q</c> é o modo silencioso do próprio pacote.
    /// </summary>
    private static readonly Dictionary<string, string> KnownSilent = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Microsoft.VCRedist.2005.x86"] = "/q",
        ["Microsoft.VCRedist.2005.x64"] = "/q",
    };

    /// <summary>Padrões de instalação silenciosa por tecnologia de instalador (os mesmos que o winget usa).</summary>
    public static string? DefaultSilent(string? installerType) => installerType switch
    {
        "nullsoft" => "/S",
        "inno" => "/SP- /VERYSILENT /SUPPRESSMSGBOXES /NORESTART",
        "burn" => "/quiet /norestart",
        _ => null,
    };
}
