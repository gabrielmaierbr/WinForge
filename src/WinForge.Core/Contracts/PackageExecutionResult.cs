namespace WinForge.Core.Contracts;

/// <summary>Resultado bruto de um instalador.</summary>
public sealed record PackageExecutionResult(int ExitCode, TimeSpan Duration, string? LogPath);
