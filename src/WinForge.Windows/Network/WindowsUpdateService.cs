using System.Text.Json;
using WinForge.Windows.Processes;

namespace WinForge.Windows.Network;

public sealed record PendingUpdate(string Title, string? Kb, bool Downloaded, long SizeBytes);

public sealed record UpdateScan(IReadOnlyList<PendingUpdate> Updates, bool RebootRequired, DateTime? LastInstall);

public interface IWindowsUpdate
{
    /// <summary>Consulta o Windows Update (somente leitura; pode levar alguns minutos). Nada é baixado nem instalado.</summary>
    Task<UpdateScan> ScanAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Consulta pela API oficial do Windows Update (Microsoft.Update.Session, script fixo). A instalação
/// fica com a tela do próprio Windows: o WinForge não força nem instala atualizações.
/// </summary>
public sealed class WindowsUpdateService : IWindowsUpdate
{
    public async Task<UpdateScan> ScanAsync(CancellationToken cancellationToken)
    {
        var powershell = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
        var r = await ProcessRunner.RunAsync(powershell, ["-NoLogo", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-Command", Script],
            null, TimeSpan.FromMinutes(10), cancellationToken).ConfigureAwait(false);
        var json = r.StandardOutput.Trim();
        if (r.ExitCode != 0 || json.Length == 0)
        {
            throw new InvalidOperationException("Não foi possível consultar o Windows Update: " + r.StandardError.Trim());
        }

        return Parse(json);
    }

    public static UpdateScan Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var updates = root.TryGetProperty("updates", out var list) && list.ValueKind == JsonValueKind.Array
            ? list.EnumerateArray().Select(static u => new PendingUpdate(
                u.GetProperty("title").GetString() ?? "?",
                u.TryGetProperty("kb", out var kb) && kb.ValueKind == JsonValueKind.String && kb.GetString() is { Length: > 0 } k ? "KB" + k : null,
                u.TryGetProperty("downloaded", out var d) && d.ValueKind == JsonValueKind.True,
                u.TryGetProperty("size", out var s) && s.ValueKind == JsonValueKind.Number ? s.GetInt64() : 0)).ToList()
            : [];
        DateTime? last = root.TryGetProperty("lastInstall", out var li) && li.ValueKind == JsonValueKind.String
            && DateTime.TryParse(li.GetString(), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind, out var dt)
            ? dt
            : null;
        return new UpdateScan(updates, root.TryGetProperty("reboot", out var rb) && rb.ValueKind == JsonValueKind.True, last);
    }

    private const string Script = """
        $ErrorActionPreference = 'Stop'
        [Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)
        $session = New-Object -ComObject Microsoft.Update.Session
        $searcher = $session.CreateUpdateSearcher()
        $result = $searcher.Search("IsInstalled=0 and IsHidden=0 and Type='Software'")
        $updates = @(foreach ($u in $result.Updates) {
          [ordered]@{ title = "$($u.Title)"; kb = "$(@($u.KBArticleIDs)[0])"; downloaded = [bool]$u.IsDownloaded; size = [int64]$u.MaxDownloadSize }
        })
        $last = $null
        try { $last = (Get-HotFix | Where-Object { $_.InstalledOn } | Sort-Object InstalledOn -Descending | Select-Object -First 1).InstalledOn.ToString('o') } catch { }
        $reboot = $false
        try { $reboot = (New-Object -ComObject Microsoft.Update.SystemInfo).RebootRequired } catch { }
        [ordered]@{ updates = $updates; reboot = [bool]$reboot; lastInstall = $last } | ConvertTo-Json -Depth 4 -Compress
        """;
}
