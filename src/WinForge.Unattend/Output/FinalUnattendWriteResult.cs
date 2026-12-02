namespace WinForge.Unattend.Output;

/// <summary>Resultado da gravação do arquivo de resposta final.</summary>
/// <param name="Path">Caminho absoluto gravado.</param>
/// <param name="Sha256">Hash SHA-256 em hexadecimal maiúsculo, para o relatório de build.</param>
/// <param name="SizeBytes">Tamanho em bytes.</param>
public sealed record FinalUnattendWriteResult(string Path, string Sha256, long SizeBytes);
