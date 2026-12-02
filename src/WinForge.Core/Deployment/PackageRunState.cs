namespace WinForge.Core.Deployment;

public sealed record PackageRunState(
    string Id,
    PackageStatus Status,
    int Attempts,
    int? ExitCode,
    string? Message,
    DateTime? StartedUtc,
    DateTime? FinishedUtc)
{
    public static PackageRunState New(string id) => new(id, PackageStatus.Pending, 0, null, null, null, null);
}
