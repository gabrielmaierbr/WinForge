namespace WinForge.Core.Project;

/// <summary>Nome do computador (<c>computer.name</c>).</summary>
public sealed record ComputerNameSettings(ComputerNameMode Mode, string? Name)
{
    public const int MaxLength = 15;

    public static ComputerNameSettings Preserve { get; } = new(ComputerNameMode.Preserve, null);

    /// <summary>Padrão de projeto novo: o Windows gera o nome sem perguntar (ADR-0017).</summary>
    public static ComputerNameSettings Random { get; } = new(ComputerNameMode.Random, null);
}
