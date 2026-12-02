namespace WinForge.Core.Catalogs;

/// <summary>Opção de lista: identificador técnico exato + nome exibido.</summary>
/// <param name="Id">Valor gravado no XML (ex.: <c>pt-BR</c>, <c>0416:00010416</c>).</param>
/// <param name="DisplayName">Texto mostrado ao usuário.</param>
public sealed record CatalogOption(string Id, string DisplayName)
{
    public override string ToString() => DisplayName;
}
