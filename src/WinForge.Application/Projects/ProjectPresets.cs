using WinForge.Core.Project;

namespace WinForge.Application.Projects;

/// <summary>Modelo pronto do Início: um projeto com escolhas já marcadas, sem ISO nem usuários.</summary>
public sealed record ProjectPreset(string Id, string Title, string Description);

/// <summary>
/// Modelos prontos embutidos no programa (<c>Projects/Presets/*.winforge.json</c>). Cada um vira um projeto novo:
/// a ISO de origem, o computador alvo e os usuários ficam por conta de quem usa.
/// </summary>
public static class ProjectPresets
{
    public static IReadOnlyList<ProjectPreset> All { get; } =
    [
        new("privacy", "Máxima privacidade", "Desliga telemetria, IA, anúncios e sugestões e remove os apps que enviam dados. A proteção do Windows continua ligada."),
        new("gaming", "Desempenho para jogos", "Prioridade para jogos, alto desempenho, sem aceleração do mouse e sem apps em segundo plano. Os apps do Xbox ficam."),
        new("developer", "Recomendado pelo desenvolvedor", "As escolhas que o autor do WinForge usa: tema escuro, debloat amplo, privacidade e ajustes para jogos."),
    ];

    /// <summary>Carrega o modelo como projeto novo (novo identificador, sem arquivo).</summary>
    public static async Task<WinForgeProject> LoadAsync(string id, CancellationToken cancellationToken)
    {
        if (!All.Any(preset => preset.Id == id))
        {
            throw new ArgumentException($"Modelo desconhecido: {id}.", nameof(id));
        }

        await using var stream = typeof(ProjectPresets).Assembly.GetManifestResourceStream($"WinForge.Presets.{id}.winforge.json")
            ?? throw new ProjectFileException($"Modelo {id} ausente do programa.");
        var project = await JsonProjectStore.LoadAsync(stream, cancellationToken).ConfigureAwait(false);
        return project with { ProjectId = Guid.NewGuid() };
    }
}
