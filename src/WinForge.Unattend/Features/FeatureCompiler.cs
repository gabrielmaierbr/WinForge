using WinForge.Core.Project;
using WinForge.Core.Validation;
using WinForge.Unattend.Features.Handlers;
using WinForge.Unattend.Security;
using WinForge.Unattend.Xml;

namespace WinForge.Unattend.Features;

/// <summary>
/// Compila o projeto sobre um documento de origem (novo ou importado). Valida antes,
/// trabalha numa cópia e devolve documento + relatório. Nunca altera a origem.
/// </summary>
public sealed class FeatureCompiler
{
    private readonly IReadOnlyList<IFeatureHandler> _handlers;

    public FeatureCompiler(IEnumerable<IFeatureHandler> handlers)
    {
        ArgumentNullException.ThrowIfNull(handlers);
        _handlers = [.. handlers];
    }

    /// <summary>Handlers da Etapa 1, na ordem das fases.</summary>
    public static FeatureCompiler CreateDefault() => new(
    [
        new EditionFeatureHandler(),
        new LocaleFeatureHandler(),
        new ComputerFeatureHandler(),
        new DomainJoinFeatureHandler(),
        new WifiFeatureHandler(),
        new OobeFeatureHandler(),
        new AccountsFeatureHandler(),
        new DebloatFeatureHandler(),
        new PersonalizationFeatureHandler(),
        new WallpaperFeatureHandler(),
        new SupportInfoFeatureHandler(),
        new ColorThemeFeatureHandler(),
        new UserFirstLogonFeatureHandler(),
        new SecurityFeatureHandler(),
        new PowerPlanFeatureHandler(),
        new NetFx3FeatureHandler(),
        new ExpectedSettingsFeatureHandler(),
        new BootstrapFeatureHandler(),
    ]);

    public CompileResult Compile(UnattendDocument source, WinForgeProject project, UnattendSecrets? secrets = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(project);

        var validation = ProjectValidator.Validate(project);
        if (validation.HasErrors)
        {
            return new CompileResult(null, validation, []);
        }

        var working = source.Clone();
        StandaloneXml.Strip(working, project.Target.ProcessorArchitecture);
        var context = new FeatureCompilationContext(working, project, secrets ?? UnattendSecrets.None);
        foreach (var handler in _handlers)
        {
            handler.Apply(context);
        }

        var report = new ValidationReport(validation.Issues.Concat(context.Issues));
        return new CompileResult(report.HasErrors ? null : context.Document, report, context.Assets, context.Files);
    }
}
