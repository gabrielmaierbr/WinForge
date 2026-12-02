namespace WinForge.Core.Deployment;

/// <summary>Estados da fila (docs/03).</summary>
public enum PackageStatus
{
    Pending,
    Running,
    Succeeded,
    RebootPending,
    Failed,
    Unknown,
    Skipped,
}
