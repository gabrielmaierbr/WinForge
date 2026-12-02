using System.Text.Json;
using WinForge.Core.Contracts;
using WinForge.Windows.Processes;

namespace WinForge.Windows.Iso;

/// <summary>
/// Monta ISO somente leitura com <c>Mount-DiskImage</c> (Windows PowerShell 5.1).
/// O caminho vai por variável de ambiente, nunca concatenado no script. Não exige administrador.
/// Se a ISO já estava montada, reutiliza a letra e não desmonta ao final.
/// </summary>
public sealed class PowerShellIsoMounter : IIsoMounter
{
    private const string PathVariable = "WINFORGE_ISO_PATH";

    private const string MountScript = """
        $ErrorActionPreference = 'Stop'
        $p = $env:WINFORGE_ISO_PATH
        $img = Get-DiskImage -ImagePath $p
        $already = [bool]$img.Attached
        if (-not $already) { $img = Mount-DiskImage -ImagePath $p -Access ReadOnly -StorageType ISO -PassThru }
        $letter = $null
        for ($i = 0; $i -lt 20 -and -not $letter; $i++) {
          $letter = ($img | Get-Volume -ErrorAction SilentlyContinue).DriveLetter
          if (-not $letter) { Start-Sleep -Milliseconds 250 }
        }
        [pscustomobject]@{ alreadyAttached = $already; driveLetter = [string]$letter } | ConvertTo-Json -Compress
        """;

    private const string DismountScript = """
        $ErrorActionPreference = 'Stop'
        Dismount-DiskImage -ImagePath $env:WINFORGE_ISO_PATH | Out-Null
        """;

    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(2);

    private static string PowerShellPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe");

    public async Task<MountedIso> MountReadOnlyAsync(string imagePath, CancellationToken cancellationToken)
    {
        var fullPath = Path.GetFullPath(imagePath);
        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException("ISO não encontrada.", fullPath);
        }

        var result = await RunAsync(MountScript, fullPath, cancellationToken).ConfigureAwait(false);
        using var json = JsonDocument.Parse(result.StandardOutput.Trim());
        var already = json.RootElement.GetProperty("alreadyAttached").GetBoolean();
        var letter = json.RootElement.GetProperty("driveLetter").GetString();
        if (string.IsNullOrWhiteSpace(letter) || letter.Length != 1 || !char.IsAsciiLetter(letter[0]))
        {
            if (!already)
            {
                await RunAsync(DismountScript, fullPath, CancellationToken.None).ConfigureAwait(false);
            }

            throw new IOException("A ISO foi montada, mas o Windows não atribuiu letra de unidade.");
        }

        return new MountedIso(fullPath, $"{char.ToUpperInvariant(letter[0])}:\\", MountedByWinForge: !already);
    }

    public async Task DismountAsync(MountedIso mounted, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mounted);
        if (mounted.MountedByWinForge)
        {
            await RunAsync(DismountScript, mounted.ImagePath, cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<ProcessResult> RunAsync(string script, string isoPath, CancellationToken cancellationToken)
    {
        var result = await ProcessRunner.RunAsync(
            PowerShellPath,
            ["-NoLogo", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-Command", script],
            new Dictionary<string, string> { [PathVariable] = isoPath },
            Timeout,
            cancellationToken).ConfigureAwait(false);

        if (result.ExitCode != 0)
        {
            throw new IOException($"Falha ao montar/desmontar a ISO: {result.StandardError.Trim()}");
        }

        return result;
    }
}
