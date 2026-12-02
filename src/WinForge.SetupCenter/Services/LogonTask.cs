using System.IO;
using System.Diagnostics;

namespace WinForge.SetupCenter.Services;

/// <summary>Remove apenas a própria tarefa de logon do WinForge quando a fila termina (docs/05 §7).</summary>
public static class LogonTask
{
    public const string FullName = @"\WinForge\WinForge Setup Center";

    public static void RemoveOwnTask()
    {
        try
        {
            var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            info.ArgumentList.Add("/Delete");
            info.ArgumentList.Add("/TN");
            info.ArgumentList.Add(FullName);
            info.ArgumentList.Add("/F");
            using var process = Process.Start(info);
            process?.WaitForExit(15000);
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // Sem a tarefa (ex.: aberto manualmente) não há nada a remover.
        }
    }
}
