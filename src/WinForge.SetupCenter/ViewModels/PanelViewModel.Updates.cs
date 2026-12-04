using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinForge.Core.Maintenance;
using WinForge.SetupCenter.Services;
using WinForge.Windows.Network;

namespace WinForge.SetupCenter.ViewModels;

/// <summary>
/// Seção "Windows Update": procura e instala tudo, repete até não sobrar nada e continua sozinho depois de cada
/// reinício (ADR-0041). Só começa por clique; reiniciar pede confirmação, salvo a opção marcada.
/// </summary>
public sealed partial class PanelViewModel
{
    private UpdateRunState? _updateRun;

    public ObservableCollection<string> UpdateLog { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(InstallUpdatesCommand), nameof(ScanUpdatesCommand), nameof(RestartForUpdatesCommand))]
    [NotifyPropertyChangedFor(nameof(IsUpdatesBusy))]
    private bool _isInstallingUpdates;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RestartForUpdatesCommand), nameof(InstallUpdatesCommand))]
    private bool _needsUpdateRestart;

    [ObservableProperty] private bool _autoRebootUpdates;

    [ObservableProperty] private string _updateRunText = "Instalar tudo procura, baixa e instala até não sobrar nenhuma atualização";

    public bool IsUpdates => SelectedSection.Key == "updates";

    public bool HasUpdateLog => UpdateLog.Count > 0;

    /// <summary>Procurando ou instalando: um único indicador no card.</summary>
    public bool IsUpdatesBusy => IsInstallingUpdates || IsScanningUpdates;

    private IWindowsUpdate CreateWindowsUpdate() => Queue.IsDemo ? new DemoData.SimulatedWindowsUpdate() : new WindowsUpdateService();

    /// <summary>Aberto pelo RunOnce: continua de onde parou.</summary>
    private void ResumeUpdatesIfAsked()
    {
        if (!Queue.ResumeUpdates || UpdateResume.Load() is not { } state)
        {
            return;
        }

        ShowSection("updates");
        _updateRun = state;
        AutoRebootUpdates = state.AutoReboot;
        Log($"Reiniciado. Continuando a partir da rodada {state.Round + 1}");
        _ = RunUpdateRoundsAsync();
    }

    private bool CanInstallUpdates() => !IsInstallingUpdates && !IsScanningUpdates && !NeedsUpdateRestart;

    [RelayCommand(CanExecute = nameof(CanInstallUpdates))]
    private async Task InstallUpdatesAsync()
    {
        if (!Confirm("Procurar, baixar e instalar todas as atualizações do Windows?\n\nPode levar bastante tempo e o computador vai precisar reiniciar. "
            + (AutoRebootUpdates ? "Os reinícios serão automáticos e o Setup Center reabre sozinho para continuar." : "Cada reinício será perguntado.")))
        {
            return;
        }

        await Queue.EnsureRestorePointAsync("instalar atualizações do Windows").ConfigureAwait(true);
        _updateRun = UpdateRunState.Start(DateTime.UtcNow, AutoRebootUpdates);
        UpdateLog.Clear();
        await RunUpdateRoundsAsync().ConfigureAwait(true);
    }

    private async Task RunUpdateRoundsAsync()
    {
        _windowsUpdate ??= CreateWindowsUpdate();
        IsInstallingUpdates = true;
        NeedsUpdateRestart = false;
        try
        {
            while (_updateRun is { } state)
            {
                UpdateRunText = $"Rodada {state.Round + 1}: procurando, baixando e instalando… pode levar muitos minutos";
                var result = await _windowsUpdate.InstallAsync(CancellationToken.None).ConfigureAwait(true);
                foreach (var title in result.Installed)
                {
                    Log("Instalada: " + title);
                }

                foreach (var title in result.Failed)
                {
                    Log("Falhou: " + title);
                }

                state = UpdateRunRules.After(state, result.Installed.Count, result.Failed.Count);
                _updateRun = state;
                var next = UpdateRunRules.Next(state, result.Found, result.Installed.Count, result.Failed.Count, result.RebootRequired);
                UpdateRunText = UpdateRunRules.Describe(next, state);
                if (next == UpdateNext.SearchAgain)
                {
                    continue;
                }

                if (next == UpdateNext.Reboot)
                {
                    NeedsUpdateRestart = true;
                    if (state.AutoReboot)
                    {
                        RestartUpdates(confirm: false);
                    }

                    return;
                }

                Log(UpdateRunText);
                _updateRun = null;
                PendingUpdates.Clear();
                UpdatesText = "Pendentes: clique em Procurar para conferir de novo";
                if (!Queue.IsDemo)
                {
                    UpdateResume.Clear();
                }

                return;
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or TimeoutException or System.Text.Json.JsonException or System.ComponentModel.Win32Exception)
        {
            UpdateRunText = "Interrompido: " + ex.Message;
            Log(UpdateRunText);
        }
        finally
        {
            IsInstallingUpdates = false;
            OnPropertyChanged(nameof(HasUpdateLog));
        }
    }

    private bool CanRestartForUpdates() => NeedsUpdateRestart && !IsInstallingUpdates;

    [RelayCommand(CanExecute = nameof(CanRestartForUpdates))]
    private void RestartForUpdates() => RestartUpdates(confirm: true);

    private void RestartUpdates(bool confirm)
    {
        if (_updateRun is not { } state || (confirm && !Confirm("Reiniciar agora para continuar o Windows Update?\n\nSalve o que estiver aberto. "
            + "Depois do logon o Setup Center reabre e continua sozinho.")))
        {
            return;
        }

        if (Queue.IsDemo)
        {
            Toast("Windows Update", "Simulado: sem reiniciar, continuando a próxima rodada");
            _ = RunUpdateRoundsAsync();
            return;
        }

        try
        {
            UpdateResume.Arm(state);
            UpdateResume.Restart();
            UpdateRunText = "Reiniciando em 15 segundos…";
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or InvalidOperationException
            or System.Security.SecurityException or System.ComponentModel.Win32Exception)
        {
            UpdateRunText = "Não foi possível reiniciar: " + ex.Message;
        }
    }

    private void Log(string line)
    {
        UpdateLog.Add($"{DateTime.Now:HH:mm}  {line}");
        OnPropertyChanged(nameof(HasUpdateLog));
    }
}
