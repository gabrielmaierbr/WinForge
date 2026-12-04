using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinForge.Application.Deployment;
using WinForge.Application.Maintenance;
using WinForge.Core.Diagnostics;
using WinForge.Windows.Recovery;

namespace WinForge.SetupCenter.ViewModels;

/// <summary>Seção "Limpeza final": instaladores já usados, arquivos temporários e componentes antigos do Windows.</summary>
public sealed partial class PanelViewModel
{
    private static readonly TimeSpan TempMinAge = TimeSpan.FromHours(1);

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RunCleanupCommand))]
    private bool _cleanInstallersChecked;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RunCleanupCommand))]
    private bool _cleanTempChecked;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RunCleanupCommand))]
    private bool _cleanComponentsChecked;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RunCleanupCommand))]
    private bool _isCleaning;

    [ObservableProperty] private string _tempText = "Calculando…";

    [ObservableProperty] private string _cleanupProgress = string.Empty;

    public bool IsCleanup => SelectedSection.Key == "cleanup";

    [RelayCommand]
    private async Task MeasureCleanupAsync()
    {
        RefreshCleanup();
        if (Queue.IsDemo)
        {
            TempText = "2,3 GB em 4.812 arquivos (com mais de 1 hora)";
            return;
        }

        var (bytes, files) = await Task.Run(() => TempCleanup.Measure(TempCleanup.DefaultFolders(), TempMinAge, DateTime.UtcNow)).ConfigureAwait(true);
        TempText = files == 0 ? "Nada para apagar" : $"{DiagnosticCatalog.FormatBytes(bytes)} em {files:N0} arquivos (com mais de 1 hora)";
    }

    private bool CanRunCleanup() => !IsCleaning && (CleanInstallersChecked || CleanTempChecked || CleanComponentsChecked);

    [RelayCommand(CanExecute = nameof(CanRunCleanup))]
    private async Task RunCleanupAsync()
    {
        var parts = new List<string>();
        if (CleanInstallersChecked)
        {
            parts.Add("instaladores já usados");
        }

        if (CleanTempChecked)
        {
            parts.Add("arquivos temporários");
        }

        if (CleanComponentsChecked)
        {
            parts.Add("componentes antigos do Windows (pode levar muitos minutos)");
        }

        if (!Confirm($"Apagar {string.Join(", ", parts)}?\n\nLogs e relatórios ficam. Não dá para desfazer."))
        {
            return;
        }

        IsCleaning = true;
        var results = new List<string>();
        try
        {
            if (CleanInstallersChecked)
            {
                CleanupProgress = "Apagando instaladores…";
                if (Queue.IsDemo)
                {
                    await Task.Delay(800).ConfigureAwait(true);
                    results.Add("Instaladores: simulado");
                }
                else
                {
                    var (freed, failed) = await Task.Run(() => InstallerCleanup.Execute(_cleanup)).ConfigureAwait(true);
                    results.Add($"Instaladores: {DiagnosticCatalog.FormatBytes(freed)} liberados" + (failed.Count > 0 ? $", {failed.Count} não apagados" : string.Empty));
                }
            }

            if (CleanTempChecked)
            {
                CleanupProgress = "Apagando arquivos temporários…";
                if (Queue.IsDemo)
                {
                    await Task.Delay(800).ConfigureAwait(true);
                    results.Add("Temporários: simulado");
                }
                else
                {
                    var r = await Task.Run(() => TempCleanup.Execute(TempCleanup.DefaultFolders(), TempMinAge, DateTime.UtcNow)).ConfigureAwait(true);
                    results.Add($"Temporários: {DiagnosticCatalog.FormatBytes(r.FreedBytes)} liberados" + (r.Skipped > 0 ? $", {r.Skipped} em uso ficaram" : string.Empty));
                }
            }

            if (CleanComponentsChecked)
            {
                CleanupProgress = "Limpando componentes do Windows (DISM)… pode levar muitos minutos";
                if (Queue.IsDemo)
                {
                    await Task.Delay(1500).ConfigureAwait(true);
                    results.Add("Componentes do Windows: simulado");
                }
                else
                {
                    try
                    {
                        var r = await new ComponentCleanup().RunAsync(CancellationToken.None).ConfigureAwait(true);
                        results.Add("Componentes do Windows: " + r.Message);
                    }
                    catch (Exception ex) when (ex is TimeoutException or System.ComponentModel.Win32Exception)
                    {
                        results.Add("Componentes do Windows: " + ex.Message);
                    }
                }
            }

            CleanupProgress = string.Join(Environment.NewLine, results);
            Toast("Limpeza concluída", Queue.IsDemo ? "Simulado: nada foi apagado" : results.Count + " etapa(s)");
        }
        finally
        {
            IsCleaning = false;
            await MeasureCleanupAsync().ConfigureAwait(true);
        }
    }
}
