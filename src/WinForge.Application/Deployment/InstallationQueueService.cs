using WinForge.Core.Contracts;
using WinForge.Core.Deployment;

namespace WinForge.Application.Deployment;

/// <summary>
/// Fila sequencial (docs/03): grava o estado antes de iniciar cada pacote e depois do resultado.
/// "Running" encontrado ao abrir = interrompido → Unknown (nunca reinstala às cegas).
/// </summary>
public sealed class InstallationQueueService
{
    private readonly PackagesManifest _manifest;
    private readonly string _manifestHash;
    private readonly IPackageExecutor _executor;
    private readonly IDeploymentStateStore _store;
    private readonly string _deploymentRoot;
    private readonly Func<DateTime> _clock;
    private DeploymentState _state;

    private InstallationQueueService(PackagesManifest manifest, string manifestHash, IPackageExecutor executor,
        IDeploymentStateStore store, string deploymentRoot, Func<DateTime> clock, DeploymentState state)
    {
        _manifest = manifest;
        _manifestHash = manifestHash;
        _executor = executor;
        _store = store;
        _deploymentRoot = deploymentRoot;
        _clock = clock;
        _state = state;
    }

    public event EventHandler<PackageRunState>? PackageChanged;

    public IReadOnlyList<ManifestPackage> Packages => _manifest.Packages;

    public DeploymentState State => _state;

    /// <summary>Pausar depois do pacote atual (não interrompe instalador em andamento).</summary>
    public bool PauseRequested { get; set; }

    public static async Task<InstallationQueueService> OpenAsync(PackagesManifest manifest, string manifestHash, IPackageExecutor executor,
        IDeploymentStateStore store, string deploymentRoot, CancellationToken cancellationToken, Func<DateTime>? clock = null)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(store);
        clock ??= static () => DateTime.UtcNow;
        var existing = await store.LoadAsync(cancellationToken).ConfigureAwait(false);

        DeploymentState state;
        if (existing is null)
        {
            state = new DeploymentState(DeploymentState.CurrentSchemaVersion, manifest.DeploymentId, manifestHash,
                [.. manifest.Packages.OrderBy(static p => p.Order).Select(static p => PackageRunState.New(p.Id))], false, clock(), null);
        }
        else
        {
            if (existing.DeploymentId != manifest.DeploymentId || !string.Equals(existing.ManifestHash, manifestHash, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException("O estado salvo pertence a outro manifesto. Revise antes de continuar.");
            }

            state = existing with
            {
                Packages = [.. existing.Packages.Select(p => p.Status == PackageStatus.Running
                    ? p with { Status = PackageStatus.Unknown, Message = "Interrompido (reinício ou fechamento). Confira se o programa foi instalado." }
                    : p)],
            };
        }

        var service = new InstallationQueueService(manifest, manifestHash, executor, store, deploymentRoot, clock, state);
        await service.SaveAsync(cancellationToken).ConfigureAwait(false);
        return service;
    }

    public bool IsFinished => _state.Packages.All(static p => p.Status is PackageStatus.Succeeded or PackageStatus.RebootPending or PackageStatus.Skipped);

    public bool HasAttention => _state.Packages.Any(static p => p.Status is PackageStatus.Failed or PackageStatus.Unknown);

    /// <summary>Executa pendentes em ordem até acabar, pausar ou encontrar falha/desconhecido.</summary>
    public Task RunAsync(CancellationToken cancellationToken) => RunAsync(null, cancellationToken);

    /// <summary>Como <see cref="RunAsync(CancellationToken)"/>, só com os pacotes que passam no filtro (ex.: uma fase).</summary>
    public async Task RunAsync(Func<ManifestPackage, bool>? filter, CancellationToken cancellationToken)
    {
        PauseRequested = false;
        foreach (var package in _manifest.Packages.Where(p => filter is null || filter(p)).OrderBy(static p => p.Order))
        {
            var run = Get(package.Id);
            if (run.Status is PackageStatus.Failed or PackageStatus.Unknown)
            {
                return;
            }

            if (run.Status != PackageStatus.Pending)
            {
                continue;
            }

            if (PauseRequested || cancellationToken.IsCancellationRequested)
            {
                return;
            }

            await UpdateAsync(run with { Status = PackageStatus.Running, Attempts = run.Attempts + 1, StartedUtc = _clock(), FinishedUtc = null, Message = null }, cancellationToken).ConfigureAwait(false);

            PackageRunState final;
            try
            {
                var result = await _executor.ExecuteAsync(package, _deploymentRoot, CancellationToken.None).ConfigureAwait(false);
                final = Get(package.Id) with { ExitCode = result.ExitCode, FinishedUtc = _clock() };
                if (package.SuccessExitCodes.Contains(result.ExitCode))
                {
                    final = final with { Status = PackageStatus.Succeeded };
                }
                else if (package.RebootExitCodes.Contains(result.ExitCode))
                {
                    final = final with { Status = PackageStatus.RebootPending, Message = null };
                }
                else
                {
                    final = final with { Status = PackageStatus.Failed, Message = $"O instalador terminou com código {result.ExitCode}." };
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or TimeoutException or System.ComponentModel.Win32Exception)
            {
                final = Get(package.Id) with { Status = PackageStatus.Failed, FinishedUtc = _clock(), Message = ex.Message };
            }

            await UpdateAsync(final, cancellationToken).ConfigureAwait(false);
            if (final.Status == PackageStatus.Failed)
            {
                return;
            }
        }
    }

    public Task RetryAsync(string id, CancellationToken cancellationToken) =>
        Transition(id, static s => s is PackageStatus.Failed or PackageStatus.Unknown, PackageStatus.Pending, null, cancellationToken);

    public Task SkipAsync(string id, CancellationToken cancellationToken) =>
        Transition(id, static s => s is PackageStatus.Failed or PackageStatus.Unknown or PackageStatus.Pending, PackageStatus.Skipped, "Ignorado pelo usuário.", cancellationToken);

    /// <summary>Marca como concluído um pacote "Desconhecido" que o usuário confirmou instalado.</summary>
    public Task ConfirmInstalledAsync(string id, CancellationToken cancellationToken) =>
        Transition(id, static s => s is PackageStatus.Unknown, PackageStatus.Succeeded, "Confirmado pelo usuário.", cancellationToken);

    public async Task CancelRemainingAsync(CancellationToken cancellationToken)
    {
        foreach (var p in _state.Packages.Where(static p => p.Status == PackageStatus.Pending).ToList())
        {
            await UpdateAsync(p with { Status = PackageStatus.Skipped, Message = "Cancelado pelo usuário." }, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task Transition(string id, Func<PackageStatus, bool> allowed, PackageStatus to, string? message, CancellationToken ct)
    {
        var run = Get(id);
        if (allowed(run.Status))
        {
            await UpdateAsync(run with { Status = to, Message = message }, ct).ConfigureAwait(false);
        }
    }

    private PackageRunState Get(string id) => _state.Packages.First(p => p.Id == id);

    private async Task UpdateAsync(PackageRunState run, CancellationToken ct)
    {
        var packages = _state.Packages.Select(p => p.Id == run.Id ? run : p).ToList();
        var finished = packages.All(static p => p.Status is PackageStatus.Succeeded or PackageStatus.RebootPending or PackageStatus.Skipped);
        _state = _state with
        {
            Packages = packages,
            RebootPending = packages.Any(static p => p.Status == PackageStatus.RebootPending),
            CompletedUtc = finished ? _clock() : null,
        };
        await SaveAsync(ct).ConfigureAwait(false);
        PackageChanged?.Invoke(this, run);
    }

    private Task SaveAsync(CancellationToken ct) => _store.SaveAsync(_state with { UpdatedUtc = _clock() }, ct);
}
