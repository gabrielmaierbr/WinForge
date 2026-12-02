namespace WinForge.Core.Debloat;

/// <summary>Alvo técnico de remoção. Identificadores exatos, nunca inferidos do rótulo.</summary>
public sealed record DebloatTarget(DebloatTargetKind Kind, string Identifier);
