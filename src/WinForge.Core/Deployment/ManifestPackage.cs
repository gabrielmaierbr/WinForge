using WinForge.Core.Applications;

namespace WinForge.Core.Deployment;

/// <summary>
/// Pacote no <c>packages.json</c> (contrato Studio → Setup Center, docs/06). <paramref name="Prepare"/>: preparação
/// fixa antes de um patch (<see cref="PatchPrepare"/>), rodada como o usuário.
/// </summary>
public sealed record ManifestPackage(
    string Id,
    string Name,
    InstallerKind Type,
    InstallMode InstallMode,
    string RelativePath,
    IReadOnlyList<string> Arguments,
    int Order,
    bool RequiresNetwork,
    IReadOnlyList<ManifestFile> Files,
    IReadOnlyList<int> SuccessExitCodes,
    IReadOnlyList<int> RebootExitCodes,
    bool RunAsUser = false,
    InstallStage Stage = InstallStage.Program,
    string? Prepare = null);
