using System.Globalization;
using System.Text;

namespace WinForge.Core.Text;

/// <summary>
/// Máscara de telefone no formato nacional do país (GeoID do Windows, ex.: <c>32</c> = Brasil).
/// Formata enquanto o usuário digita. País sem máscara conhecida ou número começando com "+"
/// fica como foi digitado.
/// </summary>
public static class PhoneFormat
{
    /// <summary>Máscaras por GeoID, da menor para a maior quantidade de dígitos.</summary>
    private static readonly Dictionary<string, string[]> Masks = new(StringComparer.Ordinal)
    {
        ["32"] = ["(##) ####-####", "(##) # ####-####"],   // Brasil: fixo e celular
        ["244"] = ["(###) ###-####"],                       // Estados Unidos
        ["39"] = ["(###) ###-####"],                        // Canadá
        ["193"] = ["### ### ###"],                          // Portugal
        ["217"] = ["### ## ## ##"],                         // Espanha
        ["166"] = ["## #### ####"],                         // México
        ["84"] = ["## ## ## ## ##"],                        // França
    };

    /// <summary>Brasil: 0800, 0300 e afins.</summary>
    private static readonly string[] BrazilTollFree = ["#### ### ####"];

    public static bool HasMask(string? geoId) => geoId is not null && Masks.ContainsKey(geoId);

    /// <summary>GeoID do Windows atual (ex.: <c>32</c> no Brasil).</summary>
    public static string CurrentGeoId()
    {
        try
        {
            return RegionInfo.CurrentRegion.GeoId.ToString(CultureInfo.InvariantCulture);
        }
        catch (ArgumentException)
        {
            return string.Empty;
        }
    }

    public static string Format(string? text, string? geoId)
    {
        if (string.IsNullOrEmpty(text) || geoId is null || !Masks.TryGetValue(geoId, out var masks))
        {
            return text ?? string.Empty;
        }

        if (text.TrimStart().StartsWith('+'))
        {
            return text;
        }

        var digits = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            if (char.IsAsciiDigit(c))
            {
                digits.Append(c);
            }
        }

        if (geoId == "32" && digits.Length > 0 && digits[0] == '0')
        {
            masks = BrazilTollFree;
        }

        var max = masks.Max(Holes);
        if (digits.Length > max)
        {
            digits.Length = max;
        }

        var mask = masks.FirstOrDefault(m => Holes(m) >= digits.Length) ?? masks[^1];
        return Apply(mask, digits.ToString());
    }

    private static int Holes(string mask) => mask.Count(static c => c == '#');

    /// <summary>Preenche a máscara até acabarem os dígitos; símbolos só entram se ainda houver dígito depois.</summary>
    private static string Apply(string mask, string digits)
    {
        var sb = new StringBuilder(mask.Length);
        var next = 0;
        foreach (var c in mask)
        {
            if (next >= digits.Length)
            {
                break;
            }

            sb.Append(c == '#' ? digits[next++] : c);
        }

        return sb.ToString();
    }
}
