using System.Text.Json;
using WinForge.Windows.Processes;

namespace WinForge.Windows.Network;

public sealed record PendingUpdate(string Title, string? Kb, bool Downloaded, long SizeBytes);

public sealed record UpdateScan(IReadOnlyList<PendingUpdate> Updates, bool RebootRequired, DateTime? LastInstall);

/// <summary>Resultado de uma rodada: <see cref="Found"/> encontradas, títulos instalados e com falha.</summary>
public sealed record UpdateInstallResult(int Found, IReadOnlyList<string> Installed, IReadOnlyList<string> Failed, bool RebootRequired);

public interface IWindowsUpdate
{
    /// <summary>Consulta o Windows Update (somente leitura; pode levar alguns minutos). Nada é baixado nem instalado.</summary>
    Task<UpdateScan> ScanAsync(CancellationToken cancellationToken);

    /// <summary>Uma rodada: procura, baixa e instala tudo o que não pede interação. Não reinicia.</summary>
    Task<UpdateInstallResult> InstallAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Windows Update pela API oficial (Microsoft.Update.Session, scripts fixos). A instalação só acontece
/// por clique na seção Windows Update do Setup Center (ADR-0041); reiniciar é sempre confirmado, salvo opção marcada.
/// </summary>
public sealed class WindowsUpdateService : IWindowsUpdate
{
    public async Task<UpdateInstallResult> InstallAsync(CancellationToken cancellationToken)
    {
        var powershell = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
        var r = await ProcessRunner.RunAsync(powershell, ["-NoLogo", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-Command", InstallScript],
            null, TimeSpan.FromHours(3), cancellationToken).ConfigureAwait(false);
        var json = r.StandardOutput.Trim();
        if (r.ExitCode != 0 || json.Length == 0)
        {
            throw new InvalidOperationException("Não foi possível instalar pelo Windows Update: " + r.StandardError.Trim());
        }

        return ParseInstall(json);
    }

    public static UpdateInstallResult ParseInstall(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        static List<string> Titles(JsonElement root, string name) =>
            root.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array
                ? [.. list.EnumerateArray().Where(static e => e.ValueKind == JsonValueKind.String).Select(static e => e.GetString()!)]
                : [];
        return new UpdateInstallResult(
            root.TryGetProperty("found", out var f) && f.ValueKind == JsonValueKind.Number ? f.GetInt32() : 0,
            Titles(root, "installed"), Titles(root, "failed"),
            root.TryGetProperty("reboot", out var rb) && rb.ValueKind == JsonValueKind.True);
    }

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

    private const string InstallScript = """
        $ErrorActionPreference = 'Stop'
        [Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)
        $session = New-Object -ComObject Microsoft.Update.Session
        $session.ClientApplicationID = 'WinForge Setup Center'
        $result = $session.CreateUpdateSearcher().Search("IsInstalled=0 and IsHidden=0 and Type='Software'")
        $found = [int]$result.Updates.Count
        $installed = @(); $failed = @(); $reboot = $false
        $list = New-Object -ComObject Microsoft.Update.UpdateColl
        foreach ($u in $result.Updates) {
          if ($u.InstallationBehavior.CanRequestUserInput) { $failed += "$($u.Title) (pede interação: instale pelo Windows Update)"; continue }
          if (-not $u.EulaAccepted) { $u.AcceptEula() }
          [void]$list.Add($u)
        }
        if ($list.Count -gt 0) {
          $downloader = $session.CreateUpdateDownloader(); $downloader.Updates = $list; [void]$downloader.Download()
          $ready = New-Object -ComObject Microsoft.Update.UpdateColl
          foreach ($u in $list) { if ($u.IsDownloaded) { [void]$ready.Add($u) } else { $failed += "$($u.Title) (não baixou)" } }
          if ($ready.Count -gt 0) {
            $installer = $session.CreateUpdateInstaller(); $installer.Updates = $ready
            $r = $installer.Install()
            for ($i = 0; $i -lt $ready.Count; $i++) {
              $code = $r.GetUpdateResult($i).ResultCode
              if ($code -eq 2 -or $code -eq 3) { $installed += "$($ready.Item($i).Title)" } else { $failed += "$($ready.Item($i).Title)" }
            }
            $reboot = [bool]$r.RebootRequired
          }
        }
        try { if ((New-Object -ComObject Microsoft.Update.SystemInfo).RebootRequired) { $reboot = $true } } catch { }
        [ordered]@{ found = $found; installed = @($installed); failed = @($failed); reboot = [bool]$reboot } | ConvertTo-Json -Depth 3 -Compress
        """;
}
