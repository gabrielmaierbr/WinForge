namespace WinForge.Windows.Installers;

/// <summary>Arquivos baixados pelo winget numa pasta de cache própria.</summary>
/// <param name="PackageFolder">Pasta inteira do download quando o MSIX trouxe dependências; senão nulo.</param>
public sealed record WingetDownloadResult(string InstallerPath, string ManifestText, long SizeBytes, string? PackageFolder = null);
