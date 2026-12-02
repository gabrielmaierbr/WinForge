using CommunityToolkit.Mvvm.ComponentModel;
using WinForge.Core.Deployment;
using Wpf.Ui.Controls;

namespace WinForge.SetupCenter.ViewModels;

public sealed partial class QueueItemViewModel(string id, string name) : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusLabel), nameof(Icon), nameof(CanRetry), nameof(CanConfirm), nameof(IsRunning), nameof(StatusKind))]
    private PackageStatus _status;

    [ObservableProperty]
    private string? _message;

    public string Id { get; } = id;

    public string Name { get; } = name;

    public bool IsRunning => Status == PackageStatus.Running;

    public bool CanRetry => Status is PackageStatus.Failed or PackageStatus.Unknown;

    public bool CanConfirm => Status == PackageStatus.Unknown;

    /// <summary>Usado nos gatilhos de cor: ok, run, warn, error, idle.</summary>
    public string StatusKind => Status switch
    {
        PackageStatus.Succeeded => "ok",
        PackageStatus.Running => "run",
        PackageStatus.RebootPending or PackageStatus.Unknown => "warn",
        PackageStatus.Failed => "error",
        _ => "idle",
    };

    public string StatusLabel => Status switch
    {
        PackageStatus.Pending => "Aguardando",
        PackageStatus.Running => "Instalando…",
        PackageStatus.Succeeded => "Concluído",
        PackageStatus.RebootPending => "Concluído · reinício pendente",
        PackageStatus.Failed => "Falhou",
        PackageStatus.Unknown => "Interrompido — confira",
        PackageStatus.Skipped => "Ignorado",
        _ => Status.ToString(),
    };

    public SymbolRegular Icon => Status switch
    {
        PackageStatus.Succeeded => SymbolRegular.CheckmarkCircle24,
        PackageStatus.Running => SymbolRegular.ArrowSync24,
        PackageStatus.RebootPending => SymbolRegular.ArrowClockwise24,
        PackageStatus.Failed => SymbolRegular.ErrorCircle24,
        PackageStatus.Unknown => SymbolRegular.Warning24,
        PackageStatus.Skipped => SymbolRegular.Dismiss24,
        _ => SymbolRegular.Circle24,
    };
}
