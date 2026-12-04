using System.Diagnostics;
using System.IO;
using Microsoft.Win32;
using WinForge.Core.Maintenance;

namespace WinForge.SetupCenter.Services;

/// <summary>
/// Continuação do Windows Update depois do reinício: o estado fica em <c>%ProgramData%\WinForge\windows-update.json</c>
/// e uma entrada RunOnce (só do WinForge) reabre o Setup Center com <c>--updates</c> no próximo logon.
/// </summary>
public static class UpdateResume
{
    public const string RunOnceName = "WinForgeWindowsUpdate";

    private const string RunOnceKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\RunOnce";

    public static string StatePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "WinForge", "windows-update.json");

    public static UpdateRunState? Load()
    {
        try
        {
            return File.Exists(StatePath) ? UpdateRunRules.Deserialize(File.ReadAllText(StatePath)) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static void Save(UpdateRunState state)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(StatePath)!);
        File.WriteAllText(StatePath, UpdateRunRules.Serialize(state));
    }

    /// <summary>Grava o estado e agenda a reabertura no próximo logon.</summary>
    public static void Arm(UpdateRunState state)
    {
        Save(state);
        var exe = Environment.ProcessPath ?? throw new InvalidOperationException("Caminho do Setup Center desconhecido.");
        using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using var key = hklm.CreateSubKey(RunOnceKey);
        key.SetValue(RunOnceName, $"\"{exe}\" --updates", RegistryValueKind.String);
    }

    /// <summary>Terminou ou foi cancelado: apaga o estado e a entrada RunOnce.</summary>
    public static void Clear()
    {
        try
        {
            File.Delete(StatePath);
            using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = hklm.OpenSubKey(RunOnceKey, writable: true);
            key?.DeleteValue(RunOnceName, throwOnMissingValue: false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            // Sem permissão ou já removido: a próxima abertura sem --updates ignora o arquivo.
        }
    }

    /// <summary>Reinicia em 15 segundos (shutdown.exe, argumentos fixos).</summary>
    public static void Restart()
    {
        var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "shutdown.exe")) { UseShellExecute = false, CreateNoWindow = true };
        foreach (var arg in new[] { "/r", "/t", "15", "/c", "WinForge: reiniciando para continuar o Windows Update" })
        {
            info.ArgumentList.Add(arg);
        }

        Process.Start(info)?.Dispose();
    }
}
