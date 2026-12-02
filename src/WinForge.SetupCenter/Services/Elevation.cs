using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;

namespace WinForge.SetupCenter.Services;

/// <summary>Garante que o Setup Center rode como administrador (a tarefa de logon já inicia elevada).</summary>
public static class Elevation
{
    public static bool IsAdministrator()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    /// <summary>Reabre este executável com "Executar como administrador". Falso se o usuário recusar.</summary>
    public static bool RelaunchElevated(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);
        var info = new ProcessStartInfo(Environment.ProcessPath ?? throw new InvalidOperationException("Caminho do executável desconhecido."))
        {
            UseShellExecute = true,
            Verb = "runas",
        };
        foreach (var arg in args)
        {
            info.ArgumentList.Add(arg);
        }

        try
        {
            using var process = Process.Start(info);
            return process is not null;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            return false;
        }
    }
}
