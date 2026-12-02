using WinForge.Core.Security;

namespace WinForge.Unattend.Features.Handlers;

/// <summary>
/// Plano de energia no specialize: <c>powercfg /setactive</c>. Em notebooks com Modern Standby o plano
/// pode estar oculto; nesse caso ele é recriado com o mesmo GUID (<c>-duplicatescheme</c>) e ativado.
/// Comando fixo (só GUIDs conhecidos), sem script na mídia.
/// </summary>
public sealed class PowerPlanFeatureHandler : IFeatureHandler
{
    public const string CommandDescription = "WinForge: plano de energia";

    public string Id => "powerPlan";

    public void Apply(FeatureCompilationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var scheme = PowerPlans.SchemeId(context.Project.Security.PowerPlan);
        if (scheme is null)
        {
            SpecializeCommands.Remove(context, CommandDescription);
            return;
        }

        SpecializeCommands.Upsert(context, CommandDescription, Command(scheme));
    }

    public static string Command(string scheme) =>
        $"cmd.exe /c \"powercfg.exe /setactive {scheme} || (powercfg.exe -duplicatescheme {scheme} {scheme} && powercfg.exe /setactive {scheme})\"";
}
