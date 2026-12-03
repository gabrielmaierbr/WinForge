using WinForge.Core.Drivers;
using WinForge.Windows.Processes;

namespace WinForge.Windows.Recovery;

public interface IRestorePoints
{
    Task<RestorePointResult> CreateAsync(string description, CancellationToken cancellationToken);

    /// <summary>Liga a Proteção do Sistema no disco do Windows (só quando o usuário pede).</summary>
    Task<RestorePointResult> EnableProtectionAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Ponto de restauração pelo <c>Checkpoint-Computer</c> do Windows PowerShell (script fixo; a descrição vai por
/// variável de ambiente). Não liga a Proteção do Sistema por conta própria.
/// </summary>
public sealed class RestorePointService : IRestorePoints
{
    public async Task<RestorePointResult> CreateAsync(string description, CancellationToken cancellationToken)
    {
        var output = await RunAsync(CreateScript, new Dictionary<string, string> { ["WF_RP_DESCRIPTION"] = description }, cancellationToken).ConfigureAwait(false);
        return Parse(output);
    }

    public async Task<RestorePointResult> EnableProtectionAsync(CancellationToken cancellationToken)
    {
        var output = await RunAsync(EnableScript, null, cancellationToken).ConfigureAwait(false);
        return Parse(output);
    }

    /// <summary>Saída do script: <c>created</c>, <c>recent</c> ou <c>error:mensagem</c>.</summary>
    public static RestorePointResult Parse(string output)
    {
        var line = (output ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault() ?? string.Empty;
        return line switch
        {
            "created" => new RestorePointResult(RestorePointOutcome.Created, null),
            "recent" => new RestorePointResult(RestorePointOutcome.Recent, null),
            _ when line.StartsWith("error:", StringComparison.Ordinal) => new RestorePointResult(RestorePointOutcome.Failed, line[6..].Trim()),
            _ => new RestorePointResult(RestorePointOutcome.Failed, line.Length == 0 ? "Sem resposta do PowerShell." : line),
        };
    }

    private static async Task<string> RunAsync(string script, IReadOnlyDictionary<string, string>? environment, CancellationToken cancellationToken)
    {
        var powershell = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
        var r = await ProcessRunner.RunAsync(powershell, ["-NoLogo", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-Command", script],
            environment, TimeSpan.FromMinutes(5), cancellationToken).ConfigureAwait(false);
        return r.StandardOutput.Trim().Length > 0 ? r.StandardOutput : "error:" + r.StandardError.Trim();
    }

    private const string CreateScript = """
        $ErrorActionPreference = 'Stop'
        [Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)
        try {
          $before = @(Get-ComputerRestorePoint -ErrorAction SilentlyContinue).Count
          Checkpoint-Computer -Description $env:WF_RP_DESCRIPTION -RestorePointType 'MODIFY_SETTINGS' -WarningAction SilentlyContinue
          $after = @(Get-ComputerRestorePoint -ErrorAction SilentlyContinue).Count
          if ($after -gt $before) { 'created' } else { 'recent' }
        } catch { 'error:' + $_.Exception.Message }
        """;

    private const string EnableScript = """
        $ErrorActionPreference = 'Stop'
        [Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)
        try { Enable-ComputerRestore -Drive ($env:SystemDrive + '\'); 'created' } catch { 'error:' + $_.Exception.Message }
        """;
}
