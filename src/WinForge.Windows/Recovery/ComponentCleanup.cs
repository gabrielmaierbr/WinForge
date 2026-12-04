using WinForge.Application.Network;
using WinForge.Windows.Processes;

namespace WinForge.Windows.Recovery;

public interface IComponentCleanup
{
    Task<SystemChangeResult> RunAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Limpeza dos componentes do Windows (DISM /StartComponentCleanup): remove versões antigas substituídas por
/// atualizações. Sem /ResetBase, as atualizações já instaladas continuam desinstaláveis.
/// </summary>
public sealed class ComponentCleanup : IComponentCleanup
{
    public async Task<SystemChangeResult> RunAsync(CancellationToken cancellationToken)
    {
        var dism = Path.Combine(Environment.SystemDirectory, "dism.exe");
        var r = await ProcessRunner.RunAsync(dism, ["/Online", "/Cleanup-Image", "/StartComponentCleanup", "/NoRestart"],
            null, TimeSpan.FromMinutes(90), cancellationToken).ConfigureAwait(false);
        return r.ExitCode is 0 or 3010
            ? new SystemChangeResult(true, r.ExitCode, "Componentes antigos do Windows removidos")
            : new SystemChangeResult(false, r.ExitCode, $"O DISM terminou com o código {r.ExitCode}");
    }
}
