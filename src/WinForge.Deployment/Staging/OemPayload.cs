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

    /// <summary>Cópia de <c>sources\sxs</c> (.NET Framework 3.5): vai para o disco com o resto, sem depender da mídia depois do 1º reinício.</summary>
    public const string NetFx3Source = "sxs";
}
