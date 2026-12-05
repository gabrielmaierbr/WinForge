using WinForge.Core.Diagnostics;

namespace WinForge.Core.Tests.Diagnostics;

public sealed class HardwareHealthRulesTests
{
    private static DiskHealth Disk(string health = "Healthy", int? wear = 2, int? temp = 35, long? errors = 0) =>
        new("SSD", "SSD", "NVMe", 500_000_000_000, health, wear, temp, errors, 1000);

    [Fact]
    public void Assess_HealthyDisk_Good() => Assert.Equal(HealthLevel.Good, HardwareHealthRules.Assess(Disk()).Level);

    [Fact]
    public void Assess_UnhealthyDisk_Bad() => Assert.Equal(HealthLevel.Bad, HardwareHealthRules.Assess(Disk("Unhealthy")).Level);

    [Theory]
    [InlineData(75, HealthLevel.Warning)]
    [InlineData(95, HealthLevel.Bad)]
    public void Assess_Wear_Levels(int wear, HealthLevel expected) => Assert.Equal(expected, HardwareHealthRules.Assess(Disk(wear: wear)).Level);

    [Fact]
    public void Assess_ReadErrors_Warning()
    {
        var verdict = HardwareHealthRules.Assess(Disk(errors: 12));

        Assert.Equal(HealthLevel.Warning, verdict.Level);
        Assert.Contains("12 erros de leitura", verdict.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public void Assess_UnknownStatusWithHotDisk_Warning() => Assert.Equal(HealthLevel.Warning, HardwareHealthRules.Assess(Disk("Unknown", null, 75, null)).Level);

    [Fact]
    public void Assess_UnknownWithoutCounters_Unknown() => Assert.Equal(HealthLevel.Unknown, HardwareHealthRules.Assess(Disk("Unknown", null, null, null)).Level);

    [Theory]
    [InlineData(50_000L, 45_000L, 10, HealthLevel.Good)]
    [InlineData(50_000L, 37_500L, 25, HealthLevel.Warning)]
    [InlineData(50_000L, 25_000L, 50, HealthLevel.Bad)]
    public void AssessBattery_Wear(long design, long full, int wear, HealthLevel expected)
    {
        var battery = new BatteryHealth("Bateria", design, full, 300);

        Assert.Equal(wear, HardwareHealthRules.WearPercent(battery));
        Assert.Equal(expected, HardwareHealthRules.Assess(battery).Level);
    }

    [Fact]
    public void AssessBattery_NoCapacity_Unknown() =>
        Assert.Equal(HealthLevel.Unknown, HardwareHealthRules.Assess(new BatteryHealth("Bateria", null, null, null)).Level);

    [Fact]
    public void MemorySummary_SlotsAndMixedSpeeds()
    {
        MemoryModule[] modules = [new("A", 8L << 30, 3200, "Kingston", "X"), new("B", 4L << 30, 2666, null, null)];

        var text = HardwareHealthRules.MemorySummary(modules, 4);

        Assert.Contains("2 de 4 slots", text, StringComparison.Ordinal);
        Assert.Contains("velocidades diferentes", text, StringComparison.Ordinal);
    }
}
