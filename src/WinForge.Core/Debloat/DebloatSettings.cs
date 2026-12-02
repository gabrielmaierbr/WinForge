namespace WinForge.Core.Debloat;

/// <summary>Itens de debloat escolhidos. Vazio = nada é removido (padrão).</summary>
public sealed record DebloatSettings(IReadOnlyList<string> SelectedIds)
{
    public static DebloatSettings None { get; } = new([]);
}
