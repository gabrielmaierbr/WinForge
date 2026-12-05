using System.Globalization;
using WinForge.Core.Text;

namespace WinForge.Core.Diagnostics;

/// <summary>Disco físico com os contadores de confiabilidade (SMART) que o Windows informa. Nulo = não informado.</summary>
public sealed record DiskHealth(string Name, string MediaType, string BusType, long SizeBytes, string HealthStatus,
    int? WearPercent, int? TemperatureC, long? ReadErrorsUncorrected, long? PowerOnHours);

/// <summary>Bateria: capacidade de fábrica e a atual (mWh) e ciclos de carga.</summary>
public sealed record BatteryHealth(string Name, long? DesignCapacity, long? FullChargeCapacity, int? CycleCount);

/// <summary>Pente de memória.</summary>
public sealed record MemoryModule(string Slot, long CapacityBytes, int? SpeedMhz, string? Manufacturer, string? PartNumber);

public sealed record HardwareHealthSnapshot(IReadOnlyList<DiskHealth> Disks, IReadOnlyList<BatteryHealth> Batteries, IReadOnlyList<MemoryModule> Memory, int? MemorySlots);

public enum HealthLevel
{
    Good,
    Warning,
    Bad,
    Unknown,
}

/// <summary>Avaliação com texto para o técnico e o relatório.</summary>
public sealed record HealthVerdict(HealthLevel Level, string Summary, string Details);

/// <summary>
/// Saúde do hardware para a entrega: só lê. Limites conservadores — aviso pede atenção, "Ruim" pede troca/backup.
/// </summary>
public static class HardwareHealthRules
{
    public static HealthVerdict Assess(DiskHealth disk)
    {
        ArgumentNullException.ThrowIfNull(disk);
        var notes = new List<string>();
        var level = disk.HealthStatus switch
        {
            "Healthy" => HealthLevel.Good,
            "Warning" => HealthLevel.Warning,
            "Unhealthy" => HealthLevel.Bad,
            _ => HealthLevel.Unknown,
        };
        if (level == HealthLevel.Bad)
        {
            notes.Add("o Windows marca o disco como com defeito");
        }
        else if (level == HealthLevel.Warning)
        {
            notes.Add("o Windows emite alerta de saúde");
        }

        if (disk.WearPercent is { } wear)
        {
            if (wear >= 90)
            {
                level = Worse(level, HealthLevel.Bad);
                notes.Add($"desgaste {wear}%");
            }
            else if (wear >= 70)
            {
                level = Worse(level, HealthLevel.Warning);
                notes.Add($"desgaste {wear}%");
            }
        }

        if (disk.TemperatureC is >= 70)
        {
            level = Worse(level, HealthLevel.Warning);
            notes.Add($"temperatura {disk.TemperatureC} °C");
        }

        if (disk.ReadErrorsUncorrected is > 0)
        {
            level = Worse(level, HealthLevel.Warning);
            notes.Add(Plural.Count(disk.ReadErrorsUncorrected.Value, "erro de leitura não corrigido", "erros de leitura não corrigidos"));
        }

        var facts = new List<string> { Kind(disk), DiagnosticCatalog.FormatBytes(disk.SizeBytes) };
        if (disk.WearPercent is { } w)
        {
            facts.Add($"desgaste {w}%");
        }

        if (disk.TemperatureC is { } t)
        {
            facts.Add($"{t} °C");
        }

        if (disk.PowerOnHours is { } h)
        {
            facts.Add($"{h.ToString("N0", CultureInfo.GetCultureInfo("pt-BR"))} h ligado");
        }

        var summary = level switch
        {
            HealthLevel.Good => "Bom",
            HealthLevel.Warning => "Atenção: " + string.Join(", ", notes),
            HealthLevel.Bad => "Ruim: " + string.Join(", ", notes) + ". Faça backup e troque o disco",
            _ => "Sem informação de saúde (o controlador não informa)",
        };
        return new HealthVerdict(level, summary, string.Join(" · ", facts));
    }

    /// <summary>Desgaste da bateria = 1 − capacidade atual / de fábrica.</summary>
    public static int? WearPercent(BatteryHealth battery)
    {
        ArgumentNullException.ThrowIfNull(battery);
        return battery is { DesignCapacity: > 0 and var design, FullChargeCapacity: > 0 and var full }
            ? (int)Math.Clamp(Math.Round(100.0 * (design - full) / design), 0, 100)
            : null;
    }

    public static HealthVerdict Assess(BatteryHealth battery)
    {
        ArgumentNullException.ThrowIfNull(battery);
        var wear = WearPercent(battery);
        var details = new List<string>();
        if (battery is { DesignCapacity: > 0, FullChargeCapacity: > 0 })
        {
            details.Add(string.Create(CultureInfo.GetCultureInfo("pt-BR"), $"{battery.FullChargeCapacity:N0} de {battery.DesignCapacity:N0} mWh"));
        }

        if (battery.CycleCount is > 0)
        {
            details.Add(Plural.Count(battery.CycleCount.Value, "ciclo", "ciclos"));
        }

        var (level, summary) = wear switch
        {
            null => (HealthLevel.Unknown, "Capacidade não informada"),
            >= 40 => (HealthLevel.Bad, $"Ruim: perdeu {wear}% da capacidade. Recomende a troca"),
            >= 20 => (HealthLevel.Warning, $"Atenção: perdeu {wear}% da capacidade"),
            _ => (HealthLevel.Good, $"Bom: perdeu {wear}% da capacidade"),
        };
        return new HealthVerdict(level, summary, string.Join(" · ", details));
    }

    public static string MemorySummary(IReadOnlyList<MemoryModule> modules, int? slots)
    {
        ArgumentNullException.ThrowIfNull(modules);
        if (modules.Count == 0)
        {
            return "Memória não informada";
        }

        var total = DiagnosticCatalog.FormatBytes(modules.Sum(static m => m.CapacityBytes));
        var used = slots is > 0 ? $"{modules.Count} de {slots} slots ocupados" : Plural.Count(modules.Count, "pente", "pentes");
        var speeds = modules.Where(static m => m.SpeedMhz is > 0).Select(static m => m.SpeedMhz!.Value).Distinct().ToList();
        var speed = speeds.Count switch
        {
            0 => string.Empty,
            1 => $" · {speeds[0]} MHz",
            _ => $" · velocidades diferentes ({string.Join("/", speeds)} MHz)",
        };
        return $"{total} · {used}{speed}";
    }

    public static string ModuleText(MemoryModule module)
    {
        ArgumentNullException.ThrowIfNull(module);
        var parts = new List<string> { DiagnosticCatalog.FormatBytes(module.CapacityBytes) };
        if (module.SpeedMhz is > 0)
        {
            parts.Add($"{module.SpeedMhz} MHz");
        }

        var brand = string.Join(" ", new[] { module.Manufacturer, module.PartNumber }.Where(static s => !string.IsNullOrWhiteSpace(s)).Select(static s => s!.Trim()));
        if (brand.Length > 0)
        {
            parts.Add(brand);
        }

        return $"{module.Slot}: {string.Join(" · ", parts)}";
    }

    public static string LevelLabel(HealthLevel level) => level switch
    {
        HealthLevel.Good => "Bom",
        HealthLevel.Warning => "Atenção",
        HealthLevel.Bad => "Ruim",
        _ => "Sem informação",
    };

    private static string Kind(DiskHealth disk)
    {
        var media = disk.MediaType switch { "SSD" => "SSD", "HDD" => "HD", _ => "Disco" };
        return disk.BusType.Equals("NVMe", StringComparison.OrdinalIgnoreCase) ? "SSD NVMe" : media + (disk.BusType is { Length: > 0 } bus && bus != "Unknown" ? $" {bus}" : string.Empty);
    }

    private static HealthLevel Worse(HealthLevel current, HealthLevel candidate) =>
        current == HealthLevel.Unknown ? candidate : (HealthLevel)Math.Max((int)current, (int)candidate);
}
