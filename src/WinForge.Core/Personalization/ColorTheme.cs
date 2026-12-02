using System.Globalization;

namespace WinForge.Core.Personalization;

/// <summary>Modo de cor do Windows e dos aplicativos.</summary>
public enum ColorTheme
{
    Preserve,
    Light,
    Dark,
}

/// <summary>Cor RGB em "#RRGGBB".</summary>
public static class HexColor
{
    /// <summary>Aceita "#RRGGBB" ou "RRGGBB" (maiúsculas ou minúsculas). Devolve "#RRGGBB" ou nulo se inválida.</summary>
    public static string? Normalize(string? text)
    {
        var t = (text ?? string.Empty).Trim().TrimStart('#');
        return t.Length == 6 && t.All(Uri.IsHexDigit) ? "#" + t.ToUpperInvariant() : null;
    }

    public static (byte R, byte G, byte B) Parse(string hex)
    {
        var n = Normalize(hex) ?? throw new FormatException($"Cor inválida: {hex}");
        var v = int.Parse(n.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return ((byte)(v >> 16), (byte)(v >> 8), (byte)v);
    }

    /// <summary>
    /// Cores de destaque da paleta do Windows (Configurações › Personalização › Cores).
    /// </summary>
    public static IReadOnlyList<string> WindowsAccents { get; } =
    [
        "#FFB900", "#FF8C00", "#F7630C", "#CA5010", "#DA3B01", "#EF6950",
        "#D13438", "#FF4343", "#E74856", "#E81123", "#EA005E", "#C30052",
        "#E3008C", "#BF0077", "#C239B3", "#9A0089", "#0078D4", "#0063B1",
        "#8E8CD8", "#6B69D6", "#8764B8", "#744DA9", "#B146C2", "#881798",
        "#0099BC", "#2D7D9A", "#00B7C3", "#038387", "#00B294", "#018574",
        "#00CC6A", "#10893E", "#7A7574", "#5D5A58", "#68768A", "#515C6B",
        "#567C73", "#486860", "#498205", "#107C10", "#767676", "#4C4A48",
        "#69797E", "#4A5459", "#647C64", "#525E54", "#847545", "#7E735F",
    ];
}
