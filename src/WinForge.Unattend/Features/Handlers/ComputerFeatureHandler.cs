using WinForge.Core.Features;
using WinForge.Core.Project;
using WinForge.Unattend.Xml;
using static WinForge.Unattend.Xml.UnattendNames;

namespace WinForge.Unattend.Features.Handlers;

/// <summary>
/// <c>computer.name</c> e <c>computer.timeZone</c> em specialize / Shell-Setup.
/// Nome aleatório usa <c>*</c>, valor documentado para geração automática.
/// </summary>
public sealed class ComputerFeatureHandler : IFeatureHandler
{
    public const string RandomComputerName = "*";

    public string Id => "computer";

    public void Apply(FeatureCompilationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var project = context.Project;

        var name = project.ComputerName.Mode switch
        {
            ComputerNameMode.Random => RandomComputerName,
            ComputerNameMode.Manual => project.ComputerName.Name!.ToUpperInvariant(),
            _ => null,
        };

        if (name is not null)
        {
            var shell = ComponentLocator.GetOrCreate(context.Document, Passes.Specialize, Components.ShellSetup, context.Architecture);
            XmlPath.SetValue(shell, name, "ComputerName");
        }

        if (project.TimeZone.Mode == ChoiceMode.Custom)
        {
            var shell = ComponentLocator.GetOrCreate(context.Document, Passes.Specialize, Components.ShellSetup, context.Architecture);
            XmlPath.SetValue(shell, project.TimeZone.Id!, "TimeZone");
        }
    }
}
