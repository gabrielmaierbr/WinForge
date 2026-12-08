using WinForge.Core.Validation;
using WinForge.Unattend.Personalization;
using WinForge.Unattend.Scripts;

namespace WinForge.Unattend.Features.Handlers;

/// <summary>
/// Segurança e sistema: <c>Scripts\Security.ps1</c> + comando "WinForge: seguranca" no specialize.
/// O bypass de requisitos grava o LabConfig no windowsPE, antes da conferência de hardware do Setup.
/// </summary>
public sealed class SecurityFeatureHandler : IFeatureHandler
{
    public const string CommandDescription = "WinForge: seguranca";

    public const string Script = @"Scripts\Security.ps1";

    /// <summary>Mesmos valores do unattend-generator de C. Schneegans.</summary>
    public static IReadOnlyList<string> BypassChecks { get; } = ["BypassTPMCheck", "BypassSecureBootCheck", "BypassRAMCheck"];

    public string Id => "security";

    public static string BypassDescription(string check) => "WinForge: " + check;

    public void Apply(FeatureCompilationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        ApplyBypass(context);
        var (edits, steps) = SecurityPlanner.Plan(context.Project.EffectiveSecurity());

        if (edits.Count == 0 && steps.Count == 0)
        {
            SpecializeCommands.Remove(context, CommandDescription);
            return;
        }

        context.AddAsset(new GeneratedAsset(Script, RegistryScriptBuilder.Build("seguranca e sistema", "Security.log", edits, steps)));
        SpecializeCommands.Upsert(context, CommandDescription, SpecializeCommands.PowerShellFile(Script));
    }

    private static void ApplyBypass(FeatureCompilationContext context)
    {
        foreach (var check in BypassChecks)
        {
            if (context.Project.Security.BypassHardwareRequirements)
            {
                WindowsPeCommands.Upsert(context, BypassDescription(check),
                    $@"reg.exe add ""HKLM\SYSTEM\Setup\LabConfig"" /v {check} /t REG_DWORD /d 1 /f");
            }
            else
            {
                WindowsPeCommands.Remove(context, BypassDescription(check));
            }
        }
    }
}
