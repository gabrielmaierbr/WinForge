using WinForge.Core.Images;
using WinForge.Core.Validation;

namespace WinForge.Deployment.Iso;

/// <summary>Estrutura da mídia de instalação encontrada na raiz montada.</summary>
public sealed record MediaLayout(
    string Root,
    InstallImageKind InstallImageKind,
    string? InstallImagePath,
    long? InstallImageBytes,
    bool SupportsBios,
    bool SupportsUefi,
    bool HasAnswerFile,
    bool HasWinForgePayload,
    IReadOnlyList<ValidationIssue> Issues)
{
    /// <summary>Arquivo acima de 4 GiB não cabe em FAT32 (pendrive UEFI padrão).</summary>
    public bool ExceedsFat32Limit => InstallImageBytes > MediaLayoutInspector.Fat32MaxFileBytes;

    public bool IsUsable => !Issues.Any(static i => i.IsError);
}
