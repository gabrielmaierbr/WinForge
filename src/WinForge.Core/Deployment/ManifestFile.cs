namespace WinForge.Core.Deployment;

/// <summary>Arquivo do pacote na mídia (caminho relativo à raiz da implantação) e hash.</summary>
public sealed record ManifestFile(string Path, string? Sha256);
