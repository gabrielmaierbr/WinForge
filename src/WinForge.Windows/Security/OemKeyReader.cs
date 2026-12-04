using Microsoft.Win32;
using WinForge.Core.Licensing;
using WinForge.Windows.Processes;

namespace WinForge.Windows.Security;

/// <summary>
/// Lê a chave OEM do firmware pelo serviço de licenciamento do Windows (sem administrador) e devolve só o final e a
/// edição. A chave inteira passa apenas pela memória deste método.
/// </summary>
public static class OemKeyReader
{
    public static async Task<OemKeyInfo> ReadAsync(CancellationToken cancellationToken)
    {
        var powershell = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
        var r = await ProcessRunner.RunAsync(powershell,
            ["-NoLogo", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-Command",
                "$s = Get-CimInstance SoftwareLicensingService -OperationTimeoutSec 30; \"$($s.OA3xOriginalProductKey)|$($s.OA3xOriginalProductKeyDescription)\""],
            null, TimeSpan.FromSeconds(60), cancellationToken).ConfigureAwait(false);
        if (r.ExitCode != 0)
        {
            throw new InvalidOperationException("Não foi possível consultar o licenciamento do Windows.");
        }

        var parts = r.StandardOutput.Trim().Split('|', 2);
        return OemKeyRules.From(parts[0], parts.Length > 1 ? parts[1] : null);
    }

    /// <summary>Edição instalada (EditionID do registro: Core, Professional…).</summary>
    public static string? InstalledEditionId()
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
        return key?.GetValue("EditionID") as string;
    }
}
