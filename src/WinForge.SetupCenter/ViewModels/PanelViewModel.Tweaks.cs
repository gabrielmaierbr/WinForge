using CommunityToolkit.Mvvm.ComponentModel;
using WinForge.Windows.Security;

namespace WinForge.SetupCenter.ViewModels;

/// <summary>
/// Chaves que valem a qualquer momento: drivers pelo Windows Update (seção Windows Update) e botão Home do controle
/// (seção Sistema). Gravam na hora; no modo demonstração nada é alterado.
/// </summary>
public sealed partial class PanelViewModel
{
    private bool _loadingTweaks;

    [ObservableProperty] private bool _driverUpdatesBlocked;

    [ObservableProperty] private bool _controllerHomeIgnoresXbox;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTweaksMessage))]
    private string? _tweaksMessage;

    public bool HasTweaksMessage => TweaksMessage is not null;

    private void LoadTweaks()
    {
        _loadingTweaks = true;
        try
        {
            DriverUpdatesBlocked = !Queue.IsDemo && DriverUpdatesSetting.IsBlocked();
            ControllerHomeIgnoresXbox = !Queue.IsDemo && ControllerHomeButtonSetting.IsIgnoringXbox();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or System.IO.IOException)
        {
            TweaksMessage = "Não foi possível ler: " + ex.Message;
        }
        finally
        {
            _loadingTweaks = false;
        }
    }

    partial void OnDriverUpdatesBlockedChanged(bool value) =>
        ApplyTweak(() => DriverUpdatesSetting.SetBlocked(value),
            value ? "O Windows Update não vai baixar drivers" : "O Windows Update volta a baixar drivers");

    partial void OnControllerHomeIgnoresXboxChanged(bool value) =>
        ApplyTweak(() => ControllerHomeButtonSetting.SetIgnoringXbox(value),
            value ? "O botão Home do controle não abre mais os aplicativos Xbox" : "O botão Home do controle volta a abrir a Game Bar");

    private void ApplyTweak(Action apply, string done)
    {
        if (_loadingTweaks)
        {
            return;
        }

        if (Queue.IsDemo)
        {
            TweaksMessage = done + " (demonstração: nada foi alterado)";
            return;
        }

        try
        {
            apply();
            TweaksMessage = done;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or System.IO.IOException)
        {
            TweaksMessage = "Não foi possível gravar: " + ex.Message;
        }
    }
}
