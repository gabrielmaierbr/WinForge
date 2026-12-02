namespace WinForge.Unattend.Features;

/// <summary>
/// Arquivo do PC do técnico copiado como está para a mídia, em
/// <c>sources\$OEM$\$1\WinForgeDeployment\{RelativePath}</c> (ex.: imagens de papel de parede).
/// </summary>
public sealed record MediaFile(string SourcePath, string RelativePath);
