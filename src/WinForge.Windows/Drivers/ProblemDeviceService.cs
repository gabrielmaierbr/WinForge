using System.Text.Json;
using WinForge.Core.Drivers;
using WinForge.Windows.Processes;

namespace WinForge.Windows.Drivers;

/// <summary>Dispositivos com problema no Gerenciador de Dispositivos (Win32_PnPEntity). Somente leitura.</summary>
public static class ProblemDeviceService
{
    public static async Task<IReadOnlyList<ProblemDevice>> ListAsync(CancellationToken cancellationToken)
    {
        var r = await ProcessRunner.RunAsync(PowerShell.Path,
            ["-NoLogo", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-Command", Script],
            null, TimeSpan.FromSeconds(90), cancellationToken).ConfigureAwait(false);
        if (r.ExitCode != 0)
        {
            throw new InvalidOperationException("Não foi possível listar os dispositivos: " + r.StandardError.Trim());
        }

        return Parse(r.StandardOutput);
    }

    public static IReadOnlyList<ProblemDevice> Parse(string json)
    {
        var text = (json ?? string.Empty).Trim();
        if (text.Length == 0)
        {
            return [];
        }

        using var doc = JsonDocument.Parse(text);
        var items = doc.RootElement.ValueKind == JsonValueKind.Array ? doc.RootElement.EnumerateArray().ToList() : [doc.RootElement];
        var list = new List<ProblemDevice>();
        foreach (var d in items)
        {
            var code = d.TryGetProperty("code", out var c) && c.TryGetInt32(out var n) ? n : 0;
            if (!ProblemDevice.IsRelevant(code))
            {
                continue;
            }

            var ids = d.TryGetProperty("ids", out var h) && h.ValueKind == JsonValueKind.Array
                ? h.EnumerateArray().Select(static x => x.GetString()).OfType<string>().Where(static x => x.Length > 0).ToList()
                : [];
            var name = d.TryGetProperty("name", out var nm) && nm.GetString() is { Length: > 0 } s ? s : "Dispositivo desconhecido";
            var cls = d.TryGetProperty("class", out var cl) && cl.GetString() is { } k ? k : string.Empty;
            list.Add(new ProblemDevice(name, cls, code, ids));
        }

        return [.. list.OrderBy(static p => p.MissingDriver ? 0 : 1).ThenBy(static p => p.Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    private const string Script = """
        $ErrorActionPreference = 'Stop'
        [Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)
        $list = @(Get-CimInstance Win32_PnPEntity -OperationTimeoutSec 60 | Where-Object { $_.ConfigManagerErrorCode -ne 0 } | ForEach-Object {
          [ordered]@{ name = "$($_.Name)"; class = "$($_.PNPClass)"; code = [int]$_.ConfigManagerErrorCode; ids = @($_.HardwareID | ForEach-Object { "$_" }) }
        })
        ConvertTo-Json -InputObject $list -Depth 4 -Compress
        """;
}
