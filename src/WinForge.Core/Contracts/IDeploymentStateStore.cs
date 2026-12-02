using WinForge.Core.Deployment;

namespace WinForge.Core.Contracts;

public interface IDeploymentStateStore
{
    Task<DeploymentState?> LoadAsync(CancellationToken cancellationToken);

    Task SaveAsync(DeploymentState state, CancellationToken cancellationToken);
}
