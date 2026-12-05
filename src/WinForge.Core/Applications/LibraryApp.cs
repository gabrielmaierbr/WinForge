namespace WinForge.Core.Applications;

/// <summary>
/// Item da biblioteca (estilo Ninite), baixado pelo winget na criação. Um item pode reunir
/// vários pacotes (ex.: "Visual C++ Pack" = 12 redistribuíveis).
/// </summary>
/// <param name="Id">ID estável do item (ex.: <c>lib.vcredist</c>).</param>
/// <param name="Name">Nome exibido.</param>
/// <param name="Category">Categoria (ordem definida em <see cref="AppLibraryCatalog.Categories"/>).</param>
/// <param name="WingetIds">IDs exatos no winget, na ordem de instalação.</param>
/// <param name="Featured">Em destaque (recomendado). Nunca vem marcado.</param>
/// <param name="RequiresNetwork">Instalador conhecido por precisar de internet.</param>
/// <param name="Unsupported">Motivo quando ainda não pode entrar na fila (item fica desativado).</param>
/// <param name="RunAsUser">Instalador recusa privilégio de administrador: o Setup Center o executa como o usuário conectado.</param>
/// <param name="Direct">Download direto do fabricante (sem winget), quando definido.</param>
/// <param name="WindowsFeature">Recurso do Windows instalado da própria mídia (sem download nem fila), quando definido.</param>
/// <param name="IconUrl">Endereço do ícone exibido no Studio (baixado uma vez e guardado em cache) ou <c>bundled:arquivo.png</c> (embutido).</param>
/// <param name="Requires">Item da biblioteca que precisa estar instalado antes (ex.: Vencord requer Discord); marcado junto.</param>
/// <param name="Excludes">Item que não pode ir junto (ex.: Vencord e Equicord modificam o mesmo Discord).</param>
/// <param name="RunArguments">Argumentos fixos de um programa portátil que aplica algo e termina (patches); sem eles, o portátil é só copiado.</param>
/// <param name="ZipExecutable">Para pacotes zip: o executável dentro do zip.</param>
/// <param name="Prepare">Preparação antes do patch (<see cref="PatchPrepare"/>): fecha o programa alvo pelo PID etc.</param>
public sealed record LibraryApp(
    string Id,
    string Name,
    string Category,
    IReadOnlyList<string> WingetIds,
    bool Featured = false,
    bool RequiresNetwork = false,
    string? Unsupported = null,
    bool RunAsUser = false,
    string? IconUrl = null,
    DirectInstaller? Direct = null,
    string? WindowsFeature = null,
    string? Requires = null,
    string? Excludes = null,
    IReadOnlyList<string>? RunArguments = null,
    string? ZipExecutable = null,
    string? Prepare = null)
{
    public bool IsSupported => Unsupported is null;
}
