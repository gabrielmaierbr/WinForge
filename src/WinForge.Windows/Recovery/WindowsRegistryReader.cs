using Microsoft.Win32;
using WinForge.Application.Verification;
using WinForge.Core.Deployment;

namespace WinForge.Windows.Recovery;

/// <summary>Lê valores do registro (somente leitura, visão de 64 bits). REG_EXPAND_SZ sem expandir.</summary>
public sealed class WindowsRegistryReader : IRegistryReader
{
    public object? Read(ExpectedHive hive, string key, string name)
    {
        using var root = hive switch
        {
            ExpectedHive.Machine => RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.LocalMachine, RegistryView.Registry64),
            ExpectedHive.LogonScreen => RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.Users, RegistryView.Registry64).OpenSubKey(".DEFAULT")!,
            _ => RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.CurrentUser, RegistryView.Registry64),
        };
        using var sub = root?.OpenSubKey(key, writable: false);
        return sub?.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
    }
}
