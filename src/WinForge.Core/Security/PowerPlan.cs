namespace WinForge.Core.Security;

/// <summary>Plano de energia ativo do computador. Preserve = o Windows decide.</summary>
public enum PowerPlan
{
    Preserve,
    Balanced,
    HighPerformance,
    PowerSaver,
}

public static class PowerPlans
{
    /// <summary>GUIDs dos planos padrão do Windows.</summary>
    public static string? SchemeId(PowerPlan plan) => plan switch
    {
        PowerPlan.Balanced => "381b4222-f694-41f0-9685-ff5bb260df2e",
        PowerPlan.HighPerformance => "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c",
        PowerPlan.PowerSaver => "a1841308-3541-4fab-bc81-f71556f20b4a",
        _ => null,
    };

    public static PowerPlan FromSchemeId(string? schemeId) => schemeId?.ToLowerInvariant() switch
    {
        "381b4222-f694-41f0-9685-ff5bb260df2e" => PowerPlan.Balanced,
        "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c" => PowerPlan.HighPerformance,
        "a1841308-3541-4fab-bc81-f71556f20b4a" => PowerPlan.PowerSaver,
        _ => PowerPlan.Preserve,
    };

    public static string Label(PowerPlan plan) => plan switch
    {
        PowerPlan.Balanced => "Equilibrado",
        PowerPlan.HighPerformance => "Alto desempenho",
        PowerPlan.PowerSaver => "Economia de energia",
        _ => "Não alterar",
    };
}
