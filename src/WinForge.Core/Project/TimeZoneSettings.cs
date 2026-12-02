using WinForge.Core.Features;

namespace WinForge.Core.Project;

/// <summary>
/// Fuso horário (<c>computer.timeZone</c>). <see cref="Id"/> é um ID do Windows
/// (ex.: <c>E. South America Standard Time</c>), não um nome IANA.
/// </summary>
public sealed record TimeZoneSettings(ChoiceMode Mode, string? Id)
{
    public static TimeZoneSettings Preserve { get; } = new(ChoiceMode.Preserve, null);
}
