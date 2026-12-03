using System.Xml.Linq;
using WinForge.Core.Applications;
using WinForge.Unattend.Features;

namespace WinForge.Deployment.Build;

/// <summary>Tudo que a geração precisa, com o projeto já compilado (snapshot imutável).</summary>
public sealed record IsoBuildRequest(
    string SourceIso,
    string OutputFile,
    bool Overwrite,
    XDocument Unattend,
    IReadOnlyList<GeneratedAsset> Assets,
    ApplicationsSettings Applications,
    string? SetupCenterExe,
    string OscdimgPath,
    IReadOnlyList<string>? DriverBackupFolders = null,
    IReadOnlyList<MediaFile>? Files = null);
