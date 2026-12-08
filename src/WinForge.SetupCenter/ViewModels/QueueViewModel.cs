using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinForge.Application.Deployment;
using WinForge.Core.Contracts;
using WinForge.Core.Deployment;
using WinForge.SetupCenter.Services;
using WinForge.Windows.Installers;

using WinForge.Windows.Security;

namespace WinForge.SetupCenter.ViewModels;

/// <summary>Fila visual (conceito 3): progresso real por contagem, repetir/ignorar, pausar, cancelar restantes.</summary>
public sealed partial class QueueViewModel(SetupCenterOptions options) : ObservableObject
{
    private InstallationQueueService? _queue;
    private string _logDirectory = string.Empty;
    private bool _taskRemoved;

    /// <summary>Fila resolvida (ou vazia) e o usuário pediu o painel.</summary>
    public event EventHandler? ContinueRequested;

    public PackagesManifest? Manifest { get; private set; }

    public DeploymentState? State => _queue?.State;

    /// <summary>Pasta da implantação (logs, estado e relatórios).</summary>
    public string? DeploymentRoot { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PauseCommand), nameof(ResumeCommand), nameof(CancelRemainingCommand), nameof(RetryCommand), nameof(SkipCommand), nameof(ConfirmInstalledCommand))]
    private bool _isRunning;

    [ObservableProperty]
    private string _title = "Preparando seu computador";

    [ObservableProperty]
    private string _subtitle = "Instalando os aplicativos selecionados.";

    [ObservableProperty]
    private string _progressText = string.Empty;

    [ObservableProperty]
    private double _progress;

    [ObservableProperty]
    private bool _isFinished;

    [ObservableProperty]
    private bool _hasAttention;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanContinue))]
    private string? _error;

    [ObservableProperty]
    private bool _pauseRequested;

    /// <summary>Aplicativo sendo instalado agora (nulo quando nada roda).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCurrent))]
    private string? _currentName;

    /// <summary>Primeiro aplicativo que falhou ou foi interrompido: repetir, ignorar ou confirmar.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAttentionItem))]
    private QueueItemViewModel? _attentionItem;

    /// <summary>Prévia do log: uma linha por evento (instalou, falhou, ignorado…).</summary>
    [ObservableProperty]
    private string _logText = string.Empty;

    public bool HasCurrent => CurrentName is not null;

    public bool HasAttentionItem => AttentionItem is not null;

    public bool IsDemo => options.Demo;

    /// <summary>Aberto pelo RunOnce depois de um reinício do Windows Update.</summary>
    public bool ResumeUpdates => options.ResumeUpdates;

    /// <summary>Ponto de restauração antes da primeira alteração (drivers, rede, sistema), compartilhado com o painel.</summary>
    public RestorePointGuard RestorePoint { get; } = new(options.Demo ? new DemoData.SimulatedRestorePoints() : new WinForge.Windows.Recovery.RestorePointService());

    /// <summary>Cria o ponto (uma vez) e registra no log da fila.</summary>
    public async Task EnsureRestorePointAsync(string reason)
    {
        var result = await RestorePoint.EnsureAsync(reason).ConfigureAwait(true);
        if (result is not null)
        {
            LogText += $"{DateTime.Now:HH:mm:ss}  {(result.Outcome == WinForge.Core.Drivers.RestorePointOutcome.Failed ? "!" : "✓")} Ponto de restauração: {RestorePoint.StatusText}{Environment.NewLine}";
        }

        RestorePoint.Record(char.ToUpper(reason[0], System.Globalization.CultureInfo.CurrentCulture) + reason[1..]);
    }

    /// <summary>"Continuar para o painel": fila concluída ou nenhuma implantação encontrada.</summary>
    public bool CanContinue => IsFinished || Error is not null;

    partial void OnIsFinishedChanged(bool value) => OnPropertyChanged(nameof(CanContinue));

    public ObservableCollection<QueueItemViewModel> Items { get; } = [];

    public async Task StartAsync()
    {
        try
        {
            IPackageExecutor executor;
            PackagesManifest manifest;
            string manifestText;
            string root;
            string statePath;

            if (options.Demo)
            {
                manifest = DemoData.WithRebootCodes();
                manifestText = DeploymentJson.Serialize(manifest);
                root = Path.Combine(Path.GetTempPath(), "WinForge-demo");
                statePath = Path.Combine(root, "State", "state.json");
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, recursive: true);
                }

                executor = new DemoData.SimulatedExecutor();
                await DemoData.CreateDriverBackupAsync(Path.Combine(root, "Drivers")).ConfigureAwait(true);
            }
            else
            {
                var located = options.Locate();
                if (located is null)
                {
                    // Computador que não veio de uma ISO do WinForge: não há fila, só o painel interessa.
                    Subtitle = "Nenhuma implantação do WinForge encontrada neste computador.";
                    IsFinished = true;
                    ContinueRequested?.Invoke(this, EventArgs.Empty);
                    return;
                }

                (var manifestPath, root) = located.Value;
                manifestText = await File.ReadAllTextAsync(manifestPath).ConfigureAwait(true);
                manifest = DeploymentJson.ReadManifest(manifestText);
                statePath = Path.Combine(root, "State", "state.json");
                executor = new InstallerExecutor(Path.Combine(root, "Logs"));
            }

            Manifest = manifest;
            DeploymentRoot = root;
            _logDirectory = Path.Combine(root, "Logs");
            _queue = await InstallationQueueService.OpenAsync(manifest, DeploymentJson.Hash(manifestText), executor,
                new AtomicDeploymentStateStore(statePath), root, CancellationToken.None).ConfigureAwait(true);
            _queue.PackageChanged += (_, run) => System.Windows.Application.Current.Dispatcher.Invoke(() => Apply(run));

            foreach (var p in manifest.Packages.OrderBy(static p => p.Order))
            {
                Items.Add(new QueueItemViewModel(p.Id, p.Name));
            }

            foreach (var run in _queue.State.Packages)
            {
                Apply(run);
            }

            // Sem aplicativos, ou aberto de novo depois da fila concluída: vai direto ao painel, sem reinstalar.
            if (Items.Count == 0 || _queue.IsFinished)
            {
                await RetryDeferredDriversAsync().ConfigureAwait(true);
                UpdateSummary();
                IsFinished = true;
                FinishDeployment();

                ContinueRequested?.Invoke(this, EventArgs.Empty);
                return;
            }

            await RunAsync().ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            Error = ex.Message;
            Subtitle = "Não foi possível abrir a fila. Nada foi reinstalado.";
        }
    }

    [RelayCommand(CanExecute = nameof(CanPause))]
    private void Pause()
    {
        if (_queue is not null)
        {
            _queue.PauseRequested = true;
            PauseRequested = true;
            Subtitle = "A fila vai pausar depois do aplicativo atual.";
        }
    }

    private bool CanPause() => IsRunning;

    [RelayCommand(CanExecute = nameof(CanResume))]
    private Task ResumeAsync() => RunAsync();

    private bool CanResume() => !IsRunning && !IsFinished && _queue is not null;

    [RelayCommand(CanExecute = nameof(CanResume))]
    private async Task CancelRemainingAsync()
    {
        if (_queue is not null)
        {
            await _queue.CancelRemainingAsync(CancellationToken.None).ConfigureAwait(true);
            UpdateSummary();
        }
    }

    [RelayCommand(CanExecute = nameof(CanResume))]
    private async Task RetryAsync(QueueItemViewModel? item)
    {
        if (_queue is not null && item is not null)
        {
            await _queue.RetryAsync(item.Id, CancellationToken.None).ConfigureAwait(true);
            await RunAsync().ConfigureAwait(true);
        }
    }

    [RelayCommand(CanExecute = nameof(CanResume))]
    private async Task SkipAsync(QueueItemViewModel? item)
    {
        if (_queue is not null && item is not null)
        {
            await _queue.SkipAsync(item.Id, CancellationToken.None).ConfigureAwait(true);
            await RunAsync().ConfigureAwait(true);
        }
    }

    [RelayCommand(CanExecute = nameof(CanResume))]
    private async Task ConfirmInstalledAsync(QueueItemViewModel? item)
    {
        if (_queue is not null && item is not null)
        {
            await _queue.ConfirmInstalledAsync(item.Id, CancellationToken.None).ConfigureAwait(true);
            await RunAsync().ConfigureAwait(true);
        }
    }

    [RelayCommand]
    private void OpenLogs()
    {
        if (string.IsNullOrEmpty(_logDirectory))
        {
            return;
        }

        Directory.CreateDirectory(_logDirectory);
        Process.Start(new ProcessStartInfo { FileName = _logDirectory, UseShellExecute = true });
    }

    [RelayCommand]
    private void Continue() => ContinueRequested?.Invoke(this, EventArgs.Empty);

    private async Task RunAsync()
    {
        if (_queue is null)
        {
            return;
        }

        IsRunning = true;
        PauseRequested = false;
        Subtitle = "Instalando os aplicativos selecionados.";
        try
        {
            // 1) Runtimes; 2) oferta de drivers (se a ISO trouxe backup); 3) programas e, por último, a pasta do usuário.
            await _queue.RunAsync(static p => p.Stage == InstallStage.Runtime, CancellationToken.None).ConfigureAwait(true);
            if (PauseRequested || _queue.HasAttention || !RuntimesDone())
            {
                return;
            }

            await OfferDriversAsync().ConfigureAwait(true);
            await _queue.RunAsync(CancellationToken.None).ConfigureAwait(true);
        }
        finally
        {
            IsRunning = false;
            UpdateSummary();
        }
    }

    private void Apply(PackageRunState run)
    {
        var item = Items.FirstOrDefault(i => i.Id == run.Id);
        if (item is not null)
        {
            var changed = item.Status != run.Status;
            item.Status = run.Status;
            item.Message = run.Message;
            if (changed)
            {
                Log(item, run);
            }
        }

        CurrentName = Items.FirstOrDefault(static i => i.Status == PackageStatus.Running)?.Name;
        AttentionItem = Items.FirstOrDefault(static i => i.Status is PackageStatus.Failed or PackageStatus.Unknown);
        UpdateSummary();
    }

    private void Log(QueueItemViewModel item, PackageRunState run)
    {
        var line = run.Status switch
        {
            PackageStatus.Running => $"→ Instalando {item.Name}…",
            PackageStatus.Succeeded => $"✓ {item.Name} instalado",
            PackageStatus.RebootPending => $"✓ {item.Name} instalado (pede reinício)",
            PackageStatus.Failed => $"✗ {item.Name} falhou" + (run.ExitCode is { } code ? $" (código {code})" : string.Empty),
            PackageStatus.Unknown => $"! {item.Name} foi interrompido — confira",
            PackageStatus.Skipped => $"– {item.Name} ignorado",
            _ => null,
        };
        if (line is not null)
        {
            LogText += $"{DateTime.Now:HH:mm:ss}  {line}{Environment.NewLine}";
        }
    }

    /// <summary>
    /// Fim da implantação (aplicativos e drivers): remove a tarefa de logon e, se a instalação pediu, libera de novo os
    /// drivers pelo Windows Update. Com drivers esperando o reinício, a tarefa fica para tentar de novo.
    /// </summary>
    private void FinishDeployment()
    {
        if (options.Demo || _taskRemoved || DeferredDrivers.Exists(DeferredDriversPath))
        {
            return;
        }

        _taskRemoved = true;
        LogonTask.RemoveOwnTask();
        try
        {
            if (DriverUpdatesSetting.RestoreIfRequested())
            {
                LogText += $"{DateTime.Now:HH:mm:ss}  ✓ O Windows Update voltou a baixar drivers{Environment.NewLine}";
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            LogText += $"{DateTime.Now:HH:mm:ss}  ! Não foi possível liberar os drivers do Windows Update: {ex.Message}{Environment.NewLine}";
        }
    }

    private void UpdateSummary()
    {
        if (_queue is null || Items.Count == 0)
        {
            return;
        }

        var done = Items.Count(static i => i.Status is PackageStatus.Succeeded or PackageStatus.RebootPending or PackageStatus.Skipped);
        Progress = done * 100.0 / Items.Count;
        ProgressText = $"{done} de {Items.Count} aplicativos concluídos";
        HasAttention = _queue.HasAttention;
        IsFinished = _queue.IsFinished;

        if (IsFinished)
        {
            FinishDeployment();
            Title = "Aplicativos instalados";
            Subtitle = _queue.State.RebootPending
                ? "Tudo pronto. Alguns aplicativos pedem reinício do computador."
                : "Tudo pronto.";
        }
        else if (HasAttention && !IsRunning)
        {
            Subtitle = "Um aplicativo precisa da sua atenção: repita, ignore ou confirme abaixo.";
        }
        else if (PauseRequested && !IsRunning)
        {
            Subtitle = "Fila pausada.";
        }

        ResumeCommand.NotifyCanExecuteChanged();
        CancelRemainingCommand.NotifyCanExecuteChanged();
    }
}
