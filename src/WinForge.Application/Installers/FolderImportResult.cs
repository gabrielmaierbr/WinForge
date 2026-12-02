using WinForge.Core.Applications;

namespace WinForge.Application.Installers;

/// <summary>Resultado da leitura da pasta: pacotes encontrados e observações (pastas ignoradas etc.).</summary>
public sealed record FolderImportResult(IReadOnlyList<InstallerPackage> Packages, IReadOnlyList<string> Notes);
