using WinForge.Core.Validation;
using WinForge.Unattend.Personalization;
using WinForge.Unattend.Scripts;

namespace WinForge.Unattend.Features.Handlers;

/// <summary>Segurança e sistema: <c>Scripts\Security.ps1</c> + comando "WinForge: seguranca" no specialize.</summary>
public sealed class SecurityFeatureHandler : IFeatureHandler
{
    public const string CommandDescription = "WinForge: seguranca";

    public const string Script = @"Scripts\Security.ps1";

    public string Id => "security";

    public void Apply(FeatureCompilationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var (edits, steps) = SecurityPlanner.Plan(context.Project.Security);

        if (edits.Count == 0 && steps.Count == 0)
        {
            SpecializeCommands.Remove(context, CommandDescription);
            return;
        }

        context.AddAsset(new GeneratedAsset(Script, RegistryScriptBuilder.Build("seguranca e sistema", "Security.log", edits, steps)));
        SpecializeCommands.Upsert(context, CommandDescription, SpecializeCommands.PowerShellFile(Script));

        context.Report(new ValidationIssue("security.requiresMedia", "security",
            $"Segurança e sistema ({edits.Count} ajuste(s)) usa um script incluído na ISO.",
            ValidationSeverity.Warning));
    }
}
