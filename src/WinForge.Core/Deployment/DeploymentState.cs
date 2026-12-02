namespace WinForge.Core.Deployment;

/// <summary><c>State\state.json</c>: estado durável da fila neste computador.</summary>
public sealed record DeploymentState(
    int SchemaVersion,
    Guid DeploymentId,
    string ManifestHash,
    IReadOnlyList<PackageRunState> Packages,
    bool RebootPending,
    DateTime UpdatedUtc,
    DateTime? CompletedUtc)
{
    public const int CurrentSchemaVersion = 1;
}
