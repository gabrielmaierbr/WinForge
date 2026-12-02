using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace WinForge.Core.Features;

/// <summary>
/// Identificador estável de recurso, por exemplo <c>locale.display</c> ou
/// <c>security.deviceEncryption</c>. Permanece igual ao traduzir rótulos.
/// Formato: segmentos separados por ponto; cada segmento começa com letra minúscula
/// e contém apenas letras e dígitos ASCII.
/// </summary>
public readonly partial record struct FeatureId
{
    private FeatureId(string value) => Value = value;

    public string Value { get; }

    public static FeatureId Parse(string value)
    {
        if (!TryParse(value, out var id))
        {
            throw new FormatException($"Identificador de recurso inválido: '{value}'.");
        }

        return id;
    }

    public static bool TryParse([NotNullWhen(true)] string? value, out FeatureId id)
    {
        if (value is not null && value.Length <= 128 && Pattern().IsMatch(value))
        {
            id = new FeatureId(value);
            return true;
        }

        id = default;
        return false;
    }

    public override string ToString() => Value ?? string.Empty;

    [GeneratedRegex(@"^[a-z][A-Za-z0-9]*(\.[a-z][A-Za-z0-9]*)+$", RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();
}
