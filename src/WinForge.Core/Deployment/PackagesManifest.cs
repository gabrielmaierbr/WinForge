namespace WinForge.Core.Deployment;

/// <summary><c>Manifests\packages.json</c>: imutável depois do build.</summary>
public sealed record PackagesManifest(int SchemaVersion, Guid DeploymentId, IReadOnlyList<ManifestPackage> Packages)
{
    public const int CurrentSchemaVersion = 1;
}
