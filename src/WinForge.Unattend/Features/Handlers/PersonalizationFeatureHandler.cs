using WinForge.Core.Validation;
using WinForge.Unattend.Personalization;
using WinForge.Unattend.Scripts;

namespace WinForge.Unattend.Features.Handlers;

/// <summary>
/// Personalização: gera <c>Scripts\Personalization.ps1</c> com os valores de registro planejados
/// e o comando "WinForge: personalizacao" no specialize (antes da criação dos perfis).
/// </summary>
public sealed class PersonalizationFeatureHandler : IFeatureHandler
{
    public const string CommandDescription = "WinForge: personalizacao";

    public const string Script = @"Scripts\Personalization.ps1";

    public string Id => "personalization";

    public void Apply(FeatureCompilationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var settings = context.Project.Personalization;
        var edits = PersonalizationPlanner.Plan(settings);

        if (edits.Count == 0 && !settings.RemoveEdgeDesktopShortcut)
        {
            SpecializeCommands.Remove(context, CommandDescription);
            return;
        }

        context.AddAsset(new GeneratedAsset(Script, PersonalizationScriptBuilder.Build(edits, settings.RemoveEdgeDesktopShortcut)));
        SpecializeCommands.Upsert(context, CommandDescription, SpecializeCommands.PowerShellFile(Script));

        context.Report(new ValidationIssue("personalization.requiresMedia", "personalization",
            $"Personalização ({edits.Count} ajuste(s)) usa um script incluído na ISO e vale para os usuários criados na instalação.",
            ValidationSeverity.Warning));
    }
}
