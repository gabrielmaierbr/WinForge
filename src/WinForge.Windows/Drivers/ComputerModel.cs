using Microsoft.Win32;

namespace WinForge.Windows.Drivers;

/// <summary>Fabricante e modelo lidos do SMBIOS no registro (rápido, sem administrador, somente leitura).</summary>
public static class ComputerModel
{
    public static (string? Manufacturer, string? Model) Read()
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS");
        return (key?.GetValue("SystemManufacturer") as string, key?.GetValue("SystemProductName") as string);
    }
}
