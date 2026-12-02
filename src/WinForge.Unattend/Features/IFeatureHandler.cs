namespace WinForge.Unattend.Features;

/// <summary>
/// Aplica um grupo de recursos ao documento. Não executa nada no host.
/// Preserve deve deixar o documento intacto.
/// </summary>
public interface IFeatureHandler
{
    string Id { get; }

    void Apply(FeatureCompilationContext context);
}
