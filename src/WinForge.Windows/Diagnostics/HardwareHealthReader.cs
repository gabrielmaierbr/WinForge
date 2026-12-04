using System.Text.Json;
using WinForge.Core.Diagnostics;
using WinForge.Windows.Processes;

namespace WinForge.Windows.Diagnostics;

public interface IHardwareHealthReader
{
    Task<HardwareHealthSnapshot> ReadAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Lê discos (Get-PhysicalDisk + Get-StorageReliabilityCounter), bateria (root\wmi) e memória (Win32_PhysicalMemory).
/// Somente leitura; o que o hardware não informa fica nulo.
/// </summary>
public sealed class HardwareHealthReader : IHardwareHealthReader
{
    public async Task<HardwareHealthSnapshot> ReadAsync(CancellationToken cancellationToken)
    {
        var powershell = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
        var r = await ProcessRunner.RunAsync(powershell, ["-NoLogo", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-Command", Script],
            null, TimeSpan.FromMinutes(2), cancellationToken).ConfigureAwait(false);
        var json = r.StandardOutput.Trim();
        if (r.ExitCode != 0 || json.Length == 0)
        {
            throw new InvalidOperationException("Não foi possível ler a saúde do hardware: " + r.StandardError.Trim());
        }

        return Parse(json);
    }

    public static HardwareHealthSnapshot Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var disks = Array(root, "disks").Select(static d => new DiskHealth(
            Str(d, "name") ?? "Disco", Str(d, "media") ?? string.Empty, Str(d, "bus") ?? string.Empty, Long(d, "size") ?? 0,
            Str(d, "health") ?? "Unknown", (int?)Long(d, "wear"), (int?)Long(d, "temp"), Long(d, "readErrors"), Long(d, "hours"))).ToList();
        var batteries = Array(root, "batteries").Select(static b => new BatteryHealth(
            Str(b, "name") ?? "Bateria", Long(b, "design"), Long(b, "full"), (int?)Long(b, "cycles"))).ToList();
        var memory = Array(root, "memory").Select(static m => new MemoryModule(
            Str(m, "slot") ?? "?", Long(m, "capacity") ?? 0, (int?)Long(m, "speed"), Str(m, "maker"), Str(m, "part"))).ToList();
        return new HardwareHealthSnapshot(disks, batteries, memory, (int?)Long(root, "slots"));
    }

    private static List<JsonElement> Array(JsonElement root, string name) =>
        root.TryGetProperty(name, out var e) ? e.ValueKind switch
        {
            JsonValueKind.Array => e.EnumerateArray().ToList(),
            JsonValueKind.Object => [e],
            _ => [],
        } : [];

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { } s && !string.IsNullOrWhiteSpace(s) ? s.Trim() : null;

    private static long? Long(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out var n) ? n : null;

    private const string Script = """
        $ErrorActionPreference = 'Stop'
        [Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)
        function N($v) { if ($null -eq $v) { $null } else { [int64]$v } }
        $disks = @(Get-PhysicalDisk | ForEach-Object {
          $c = $null
          try { $c = $_ | Get-StorageReliabilityCounter -ErrorAction Stop } catch { }
          [ordered]@{ name = "$($_.FriendlyName)"; media = "$($_.MediaType)"; bus = "$($_.BusType)"; size = [int64]$_.Size; health = "$($_.HealthStatus)";
                      wear = $(if ($c) { N $c.Wear } else { $null }); temp = $(if ($c -and $c.Temperature) { N $c.Temperature } else { $null });
                      readErrors = $(if ($c) { N $c.ReadErrorsUncorrected } else { $null }); hours = $(if ($c) { N $c.PowerOnHours } else { $null }) } })
        $batteries = @()
        try {
          $static = @(Get-CimInstance -Namespace root\wmi -ClassName BatteryStaticData -ErrorAction Stop)
          $full = @(Get-CimInstance -Namespace root\wmi -ClassName BatteryFullChargedCapacity -ErrorAction Stop)
          $cycles = @(); try { $cycles = @(Get-CimInstance -Namespace root\wmi -ClassName BatteryCycleCount -ErrorAction Stop) } catch { }
          for ($i = 0; $i -lt $static.Count; $i++) {
            $batteries += [ordered]@{ name = "$($static[$i].DeviceName)"; design = N $static[$i].DesignedCapacity;
                                      full = $(if ($i -lt $full.Count) { N $full[$i].FullChargedCapacity } else { $null }); cycles = $(if ($i -lt $cycles.Count) { N $cycles[$i].CycleCount } else { $null }) }
          }
        } catch { }
        $memory = @(Get-CimInstance Win32_PhysicalMemory | ForEach-Object {
          $speed = if ($_.ConfiguredClockSpeed) { $_.ConfiguredClockSpeed } else { $_.Speed }
          $maker = "$($_.Manufacturer)".Trim(); if ($maker -eq 'Unknown') { $maker = '' }
          $part = "$($_.PartNumber)".Trim(); if ($part -eq 'Unknown') { $part = '' }
          [ordered]@{ slot = ("$($_.BankLabel) $($_.DeviceLocator)").Trim(); capacity = [int64]$_.Capacity; speed = N $speed; maker = $maker; part = $part } })
        $slots = $null
        try { $slots = N ((Get-CimInstance Win32_PhysicalMemoryArray | Measure-Object -Property MemoryDevices -Sum).Sum) } catch { }
        [ordered]@{ disks = $disks; batteries = $batteries; memory = $memory; slots = $slots } | ConvertTo-Json -Depth 4 -Compress
        """;
}
