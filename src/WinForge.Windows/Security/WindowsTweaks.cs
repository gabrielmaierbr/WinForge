using Microsoft.Win32;

namespace WinForge.Windows.Security;

/// <summary>
/// Drivers pelo Windows Update (base: "updates-driver-controls" do Winhance): política
/// <c>ExcludeWUDriversInQualityUpdate = 1</c> e "Configurações de instalação de dispositivo" em Não
/// (<c>DriverSearching\SearchOrderConfig = 0</c>). Liberar apaga a política e volta o SearchOrderConfig a 1 (padrão).
/// </summary>
public static class DriverUpdatesSetting
{
    public const string PolicyKey = @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate";
    public const string PolicyName = "ExcludeWUDriversInQualityUpdate";
    public const string SearchKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\DriverSearching";
    public const string SearchName = "SearchOrderConfig";

    /// <summary>Marcador gravado na instalação: liberar de novo quando a fila e os drivers terminarem.</summary>
    public const string RestoreMarkerKey = @"SOFTWARE\WinForge";
    public const string RestoreMarkerName = "RestoreDriverUpdates";

    public static bool IsBlocked()
    {
        using var key = Registry.LocalMachine.OpenSubKey(PolicyKey);
        return key?.GetValue(PolicyName) is int value && value == 1;
    }

    /// <summary>Exige administrador.</summary>
    public static void SetBlocked(bool blocked)
    {
        using (var policy = Registry.LocalMachine.CreateSubKey(PolicyKey, writable: true))
        {
            if (blocked)
            {
                policy.SetValue(PolicyName, 1, RegistryValueKind.DWord);
            }
            else
            {
                policy.DeleteValue(PolicyName, throwOnMissingValue: false);
            }
        }

        using var search = Registry.LocalMachine.CreateSubKey(SearchKey, writable: true);
        search.SetValue(SearchName, blocked ? 0 : 1, RegistryValueKind.DWord);
    }

    /// <summary>Se a instalação pediu, libera os drivers do Windows Update e apaga o marcador. Verdadeiro quando liberou.</summary>
    public static bool RestoreIfRequested()
    {
        using var marker = Registry.LocalMachine.OpenSubKey(RestoreMarkerKey, writable: true);
        if (marker?.GetValue(RestoreMarkerName) is not int value || value != 1)
        {
            return false;
        }

        SetBlocked(false);
        marker.DeleteValue(RestoreMarkerName, throwOnMissingValue: false);
        return true;
    }
}

/// <summary>
/// Botão Xbox/Home do controle (base: Winhance): <c>HKCU\Software\Microsoft\GameBar\UseNexusForGameBarEnabled = 0</c>
/// impede que ele abra a Game Bar/apps Xbox, deixando o botão para a Steam (Big Picture).
/// </summary>
public static class ControllerHomeButtonSetting
{
    public const string Key = @"Software\Microsoft\GameBar";
    public const string Name = "UseNexusForGameBarEnabled";

    /// <summary>Verdadeiro quando o botão está livre dos apps Xbox (valor 0).</summary>
    public static bool IsIgnoringXbox()
    {
        using var key = Registry.CurrentUser.OpenSubKey(Key);
        return key?.GetValue(Name) is int value && value == 0;
    }

    public static void SetIgnoringXbox(bool ignore)
    {
        using var key = Registry.CurrentUser.CreateSubKey(Key, writable: true);
        key.SetValue(Name, ignore ? 0 : 1, RegistryValueKind.DWord);
    }
}
