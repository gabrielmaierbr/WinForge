namespace WinForge.Deployment.Staging;

/// <summary>Caminhos do payload na mídia e no computador instalado.</summary>
public static class OemPayload
{
    /// <summary>Relativo à raiz da mídia.</summary>
    public const string MediaRoot = @"sources\$OEM$\$1\WinForgeDeployment";

    public const string SetupCenterExe = @"Runtime\WinForge.SetupCenter.exe";

    public const string PackagesManifest = @"Manifests\packages.json";

    /// <summary>Backup de drivers copiado como está (com <c>driver-backup.json</c>).</summary>
    public const string Drivers = "Drivers";
}
