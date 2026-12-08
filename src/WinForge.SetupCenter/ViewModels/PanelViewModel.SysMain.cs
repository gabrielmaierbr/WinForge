using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinForge.Core.Security;

namespace WinForge.SetupCenter.ViewModels;

/// <summary>Seção "Sistema": SysMain (Superfetch), com a recomendação pelo tipo de disco (como no Winhance).</summary>
public sealed partial class PanelViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SysMainStatusText))]
    private bool _sysMainEnabled;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SysMainStatusText))]
    private bool _sysMainRunning;

    [ObservableProperty] private bool _sysMainAvailable;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SysMainOff))]
    private bool _sysMainWanted;

    [ObservableProperty] private string _sysMainDisksText = "Discos: verificando…";

    [ObservableProperty] private string _sysMainAdvice = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSysMainMessage))]
    private string? _sysMainMessage;

    [ObservableProperty] private string _sysMainMessageKind = "ok";

    public bool SysMainOff
    {
        get => !SysMainWanted;
        set => SysMainWanted = !value;
    }

    public bool HasSysMainMessage => SysMainMessage is not null;

    public string SysMainStatusText => !SysMainAvailable ? "Serviço não encontrado"
        : SysMainEnabled ? (SysMainRunning ? "Ligado e em execução" : "Ligado") : "Desligado";

    private async Task LoadSysMainAsync()
    {
        try
        {
            var state = await _system!.ReadSysMainAsync(CancellationToken.None).ConfigureAwait(true);
            SysMainAvailable = state.Exists;
            SysMainEnabled = state.Enabled;
            SysMainRunning = state.Running;
            SysMainWanted = state.Enabled;
            var names = state.MediaTypes.Select(static m => m switch { "HDD" => "HD", "SSD" => "SSD", _ => "desconhecido" }).ToList();
            SysMainDisksText = names.Count == 0 ? "Discos: tipo não informado" : "Discos: " + string.Join(", ", names);
            SysMainAdvice = SysMainRules.Recommended(state.MediaTypes) switch
            {
                true => "Recomendado: ligado (há HD; o pré-carregamento acelera a abertura dos programas)",
                false => "Recomendado: desligado (só SSD; o ganho é mínimo)",
                _ => "Sem recomendação: o tipo de algum disco é desconhecido",
            };
            OnPropertyChanged(nameof(SysMainStatusText));
        }
        catch (Exception ex) when (ex is InvalidOperationException or TimeoutException or System.ComponentModel.Win32Exception)
        {
            ShowSysMain("Não foi possível ler o Super Fetch: " + ex.Message, "error");
        }
    }

    [RelayCommand(CanExecute = nameof(SystemIdle))]
    private async Task ApplySysMainAsync()
    {
        if (SysMainWanted == SysMainEnabled)
        {
            ShowSysMain(SysMainEnabled ? "O Super Fetch já está ligado." : "O Super Fetch já está desligado.", "muted");
            return;
        }

        IsSystemBusy = true;
        await Queue.EnsureRestorePointAsync(SysMainWanted ? "ligar o Super Fetch" : "desligar o Super Fetch").ConfigureAwait(true);
        try
        {
            var r = await _system!.SetSysMainAsync(SysMainWanted, CancellationToken.None).ConfigureAwait(true);
            ShowSysMain(r.Message, r.Succeeded ? "ok" : "error");
            if (r.Succeeded)
            {
                SysMainEnabled = SysMainWanted;
                SysMainRunning = SysMainWanted;
            }
        }
        finally
        {
            IsSystemBusy = false;
        }
    }

    private void ShowSysMain(string message, string kind)
    {
        SysMainMessageKind = kind;
        SysMainMessage = message;
    }
}
