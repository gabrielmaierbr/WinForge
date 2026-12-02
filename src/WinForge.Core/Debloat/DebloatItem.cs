namespace WinForge.Core.Debloat;

/// <summary>Opção da lista de debloat (docs/01 §4.4.12).</summary>
/// <param name="Id">ID estável (ex.: <c>debloat.calculator</c>).</param>
/// <param name="Label">Rótulo exibido: nome do app no Windows em português.</param>
/// <param name="Targets">Alvos técnicos removidos.</param>
/// <param name="HighImpact">Exige atenção: afeta funções importantes ou é difícil reinstalar.</param>
/// <param name="Beta">Experimental na lista de referência.</param>
public sealed record DebloatItem(string Id, string Label, IReadOnlyList<DebloatTarget> Targets, bool HighImpact = false, bool Beta = false);
