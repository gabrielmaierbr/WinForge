using System.Globalization;
using Microsoft.Win32;
using WinForge.Application.Verification;
using WinForge.Core.Deployment;
using WinForge.Core.Personalization;

namespace WinForge.Windows.Recovery;

/// <summary>
/// "Aplicar" da Conferência: grava o valor esperado (visão de 64 bits). HKCU é o do usuário conectado (o Setup Center
/// roda elevado com o mesmo usuário); HKLM exige administrador.
/// </summary>
public sealed class WindowsRegistryWriter : IRegistryWriter
{
    public void Write(ExpectedValue value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.SettingId == BlankIcon.SettingId && string.Equals(value.Value, BlankIcon.RegistryPath, StringComparison.OrdinalIgnoreCase))
        {
            // A seta dos atalhos aponta para um arquivo: sem ele, o valor sozinho não adianta.
            var icon = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), BlankIcon.FileName);
            if (!File.Exists(icon))
            {
                File.WriteAllBytes(icon, Convert.FromBase64String(BlankIcon.Base64));
            }
        }

        using var baseKey = value.Hive switch
        {
            ExpectedHive.Machine => RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.LocalMachine, RegistryView.Registry64),
            ExpectedHive.LogonScreen => RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.Users, RegistryView.Registry64),
            _ => RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.CurrentUser, RegistryView.Registry64),
        };
        var path = value.Hive == ExpectedHive.LogonScreen ? @".DEFAULT\" + value.Key : value.Key;
        using var key = baseKey.CreateSubKey(path, writable: true);
        switch (value.Kind)
        {
            case "dWord":
                var number = long.Parse(value.Value, NumberStyles.Integer, CultureInfo.InvariantCulture);
                key.SetValue(value.Name, unchecked((int)number), RegistryValueKind.DWord);
                break;
            case "expandText":
                key.SetValue(value.Name, value.Value, RegistryValueKind.ExpandString);
                break;
            default:
                key.SetValue(value.Name, value.Value, RegistryValueKind.String);
                break;
        }
    }
}
