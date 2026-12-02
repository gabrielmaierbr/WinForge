using WinForge.Core.Project;

namespace WinForge.Core.Images;

/// <summary>Imagem (edição) dentro de install.wim/esd, lida dos metadados XML do arquivo.</summary>
/// <param name="Index">Índice da imagem (1..n). Nunca assumir índice fixo.</param>
/// <param name="Name">Nome técnico (ex.: "Windows 11 Pro").</param>
/// <param name="DisplayName">Nome exibido, quando houver.</param>
/// <param name="EditionId">EDITIONID (ex.: Professional, Core).</param>
/// <param name="Architecture">Arquitetura, ou nulo se desconhecida.</param>
/// <param name="Major">Versão principal.</param>
/// <param name="Build">Build (ex.: 26200).</param>
/// <param name="SpBuild">Revisão (UBR).</param>
/// <param name="Languages">Idiomas presentes na imagem.</param>
/// <param name="DefaultLanguage">Idioma padrão.</param>
/// <param name="TotalBytes">Tamanho expandido aproximado.</param>
public sealed record ImageEdition(
    int Index,
    string Name,
    string? DisplayName,
    string? EditionId,
    TargetArchitecture? Architecture,
    int? Major,
    int? Build,
    int? SpBuild,
    IReadOnlyList<string> Languages,
    string? DefaultLanguage,
    long? TotalBytes)
{
    /// <summary>Windows 11 é identificado pela build (≥ 22000), não pelo "10.0".</summary>
    public bool IsWindows11 => Major == 10 && Build >= 22000;

    public string FullBuild => Build is null ? "desconhecida" : SpBuild is null ? $"{Build}" : $"{Build}.{SpBuild}";

    public string Label => DisplayName ?? Name;
}
