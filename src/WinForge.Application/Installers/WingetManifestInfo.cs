namespace WinForge.Application.Installers;

/// <summary>Campos do manifesto salvo pelo <c>winget download</c> que o WinForge usa.</summary>
public sealed record WingetManifestInfo(
    string? PackageIdentifier,
    string? PackageName,
    string? PackageVersion,
    string? InstallerType,
    string? Silent,
    string? SilentWithProgress,
    string? Custom);
