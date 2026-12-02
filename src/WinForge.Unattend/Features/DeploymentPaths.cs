namespace WinForge.Unattend.Features;

/// <summary>Caminhos da implantação no computador sendo instalado.</summary>
public static class DeploymentPaths
{
    /// <summary>Pasta copiada de <c>sources\$OEM$\$1\WinForgeDeployment</c>.</summary>
    public const string TargetRoot = @"%SystemDrive%\WinForgeDeployment";

    public const string DebloatScript = @"Scripts\Debloat.ps1";

    public static string OnTarget(string relativePath) => $@"{TargetRoot}\{relativePath}";
}
