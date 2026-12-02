namespace WinForge.Core.Contracts;

/// <summary>Montagem somente leitura de ISO (implementada em WinForge.Windows).</summary>
public interface IIsoMounter
{
    Task<MountedIso> MountReadOnlyAsync(string imagePath, CancellationToken cancellationToken);

    /// <summary>Desmonta apenas se a montagem foi feita pelo WinForge.</summary>
    Task DismountAsync(MountedIso mounted, CancellationToken cancellationToken);
}
