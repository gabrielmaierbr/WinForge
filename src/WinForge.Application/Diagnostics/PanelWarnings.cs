using WinForge.Core.Deployment;
using WinForge.Core.Diagnostics;

namespace WinForge.Application.Diagnostics;

/// <summary>Avisos da Visão geral do painel. Só informam: nenhum aviso aplica nada.</summary>
public static class PanelWarnings
{
    public static IReadOnlyList<string> Build(DeploymentState? state, DiagnosticsSnapshot? diagnostics)
    {
        var warnings = new List<string>();
        if (state is not null)
        {
            var failed = state.Packages.Count(static p => p.Status is PackageStatus.Failed or PackageStatus.Unknown);
            if (failed > 0)
            {
                warnings.Add(failed == 1
                    ? "1 aplicativo não foi instalado. Veja em Aplicativos."
                    : $"{failed} aplicativos não foram instalados. Veja em Aplicativos.");
            }

            var notRun = state.Packages.Count(static p => p.Status is PackageStatus.Pending);
            if (notRun > 0)
            {
                warnings.Add(notRun == 1 ? "1 aplicativo ficou sem instalar." : $"{notRun} aplicativos ficaram sem instalar.");
            }

            if (state.RebootPending)
            {
                warnings.Add("Reinicie o computador para concluir a instalação de alguns aplicativos.");
            }
        }

        if (diagnostics is null)
        {
            return warnings;
        }

        if (Available(diagnostics, "reboot.pending") is { } reboot && reboot.StartsWith("Sim", StringComparison.Ordinal))
        {
            warnings.Add("O Windows está aguardando um reinício.");
        }

        if (Available(diagnostics, "network.connectivity") is { } connectivity && !connectivity.Contains("internet", StringComparison.Ordinal))
        {
            warnings.Add("Nenhuma conexão com a internet foi detectada.");
        }

        if (Available(diagnostics, "licensing.activation") is { } activation && !activation.StartsWith("Ativado", StringComparison.Ordinal))
        {
            warnings.Add("O Windows não está ativado.");
        }

        if (Available(diagnostics, "devices.problems") is { } devices && devices != "Nenhum")
        {
            warnings.Add("Há dispositivos com problema. Veja em Diagnóstico.");
        }

        return warnings;
    }

    private static string? Available(DiagnosticsSnapshot snapshot, string id) =>
        snapshot.Find(id) is { Status: ProbeStatus.Available, Value: { } value } ? value : null;
}
