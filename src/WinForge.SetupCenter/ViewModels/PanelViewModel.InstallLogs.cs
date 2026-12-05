using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinForge.Application.Maintenance;
using Wpf.Ui.Controls;

namespace WinForge.SetupCenter.ViewModels;

/// <summary>Seção "Diagnóstico": pacote zip com os logs da instalação, para descobrir o que falhou.</summary>
public sealed partial class PanelViewModel
{
    [ObservableProperty] private string _installLogsText = "Procurando os logs da instalação…";

    private IReadOnlyList<LogSource> InstallLogSources() => InstallLogBundle.Sources(
        Environment.GetFolderPath(Environment.SpecialFolder.Windows),
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        Queue.DeploymentRoot);

    private async Task LoadInstallLogsAsync()
    {
        var sources = InstallLogSources();
        var (files, errors) = await Task.Run(() => InstallLogBundle.Peek(sources)).ConfigureAwait(true);
        InstallLogsText = files == 0 ? "Nenhum log da instalação encontrado."
            : errors == 0 ? $"{files} arquivos de log · o Windows Setup não registrou erros"
            : $"{files} arquivos de log · {errors} linhas no setuperr.log (erros do Windows Setup)";
    }

    [RelayCommand]
    private async Task SaveInstallLogsAsync()
    {
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Salvar o pacote de diagnóstico da instalação",
            Filter = "Arquivo zip (*.zip)|*.zip",
            FileName = $"Diagnostico-{Environment.MachineName}-{DateTime.Now:yyyy-MM-dd-HHmm}.zip",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            var header = $"WinForge Setup Center · {Environment.MachineName} · {Environment.OSVersion.VersionString} · {DateTime.Now:yyyy-MM-dd HH:mm}";
            var sources = InstallLogSources();
            var summary = await Task.Run(() => InstallLogBundle.CreateAsync(dialog.FileName, sources, header, CancellationToken.None)).ConfigureAwait(true);
            _snackbar.Show("Pacote de diagnóstico salvo", $"{summary.Files} arquivos · {dialog.FileName}", ControlAppearance.Secondary,
                new SymbolIcon(SymbolRegular.CheckmarkCircle24) { Filled = true }, TimeSpan.FromSeconds(5));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            _snackbar.Show("Não foi possível salvar", ex.Message, ControlAppearance.Danger,
                new SymbolIcon(SymbolRegular.ErrorCircle24), TimeSpan.FromSeconds(8));
        }
    }
}
