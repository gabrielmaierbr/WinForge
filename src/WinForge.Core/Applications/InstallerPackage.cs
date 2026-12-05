namespace WinForge.Core.Applications;

/// <summary>
/// Pacote a instalar pelo Setup Center. Caminhos referem-se ao PC do técnico;
/// na ISO viram caminhos relativos em <c>Installers\&lt;Id&gt;\</c>.
/// </summary>
/// <param name="Id">ID estável do pacote (minúsculas, letras/dígitos/ponto/hífen).</param>
/// <param name="Name">Nome exibido.</param>
/// <param name="Source">Origem: pasta local ou biblioteca.</param>
/// <param name="Kind">MSI ou EXE (do arquivo principal).</param>
/// <param name="MainFile">Arquivo principal (caminho completo no PC do técnico).</param>
/// <param name="PackageFolder">Pasta inteira do pacote (subpasta) ou nulo para arquivo solto.</param>
/// <param name="SizeBytes">Tamanho total (arquivo ou pasta).</param>
/// <param name="Mode">Modo de instalação.</param>
/// <param name="Arguments">Argumentos já separados (passados via ArgumentList, nunca por shell).</param>
/// <param name="Include">Se entra na fila.</param>
/// <param name="RequiresNetwork">Instalador precisa de internet no computador instalado.</param>
/// <param name="WingetId">ID no winget quando veio da biblioteca.</param>
/// <param name="Signer">Editor da assinatura Authenticode válida, ou nulo.</param>
/// <param name="RunAsUser">Executar sem privilégio de administrador, como o usuário conectado.</param>
public sealed record InstallerPackage(
    string Id,
    string Name,
    PackageSource Source,
    InstallerKind Kind,
    string MainFile,
    string? PackageFolder,
    long SizeBytes,
    InstallMode Mode,
    IReadOnlyList<string> Arguments,
    bool Include = true,
    bool RequiresNetwork = false,
    string? WingetId = null,
    string? Signer = null,
    bool RunAsUser = false,
    string? Prepare = null);
