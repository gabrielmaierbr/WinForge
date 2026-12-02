using WinForge.Core.Debloat;
using WinForge.Core.Validation;
using WinForge.Unattend.Scripts;

namespace WinForge.Unattend.Features.Handlers;

/// <summary>
/// Debloat: gera <c>Scripts\Debloat.ps1</c> e um RunSynchronousCommand no specialize
/// identificado pela descrição (idempotente; preserva comandos de terceiros).
/// </summary>
public sealed class DebloatFeatureHandler : IFeatureHandler
{
    public const string CommandDescription = "WinForge: debloat";

    public static readonly string CommandPath = SpecializeCommands.PowerShellFile(DeploymentPaths.DebloatScript);

    public string Id => "debloat";

    public void Apply(FeatureCompilationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var items = DebloatCatalog.Resolve(context.Project.Debloat.SelectedIds);

        if (items.Count == 0)
        {
            SpecializeCommands.Remove(context, CommandDescription);
            return;
        }

        context.AddAsset(new GeneratedAsset(DeploymentPaths.DebloatScript, DebloatScriptBuilder.Build(items)));
        SpecializeCommands.Upsert(context, CommandDescription, CommandPath);

        context.Report(new ValidationIssue("debloat.requiresMedia", "debloat",
            $"Debloat de {items.Count} item(ns) usa um script incluído na ISO. O autounattend.xml sozinho não remove nada.",
            ValidationSeverity.Warning));
    }
}
