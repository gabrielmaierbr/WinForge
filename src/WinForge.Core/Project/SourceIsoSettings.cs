namespace WinForge.Core.Project;

/// <summary>ISO de origem escolhida e índice da edição de destino. A ISO nunca é alterada.</summary>
/// <param name="Path">Caminho da ISO no PC do técnico (não vai para o computador instalado).</param>
/// <param name="ImageIndex">Índice da edição em install.wim/esd.</param>
/// <param name="EditionName">Nome da edição, para exibição e conferência.</param>
public sealed record SourceIsoSettings(string? Path, int? ImageIndex, string? EditionName)
{
    public static SourceIsoSettings None { get; } = new(null, null, null);
}
