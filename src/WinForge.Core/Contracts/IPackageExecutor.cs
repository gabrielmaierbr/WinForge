using WinForge.Core.Deployment;

namespace WinForge.Core.Contracts;

/// <summary>Executa um pacote (MSI/EXE). Implementações reais só rodam no computador instalado.</summary>
public interface IPackageExecutor
{
    Task<PackageExecutionResult> ExecuteAsync(ManifestPackage package, string deploymentRoot, CancellationToken cancellationToken);
}
