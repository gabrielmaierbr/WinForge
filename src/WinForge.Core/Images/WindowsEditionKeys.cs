using System.Text.RegularExpressions;

namespace WinForge.Core.Images;

/// <summary>
/// Chaves genéricas de instalação publicadas pela Microsoft: só escolhem a edição durante a instalação,
/// não ativam o Windows. Mesma lista do unattend-generator de C. Schneegans (WindowsEdition.json).
/// </summary>
public static partial class WindowsEditionKeys
{
    private static readonly Dictionary<string, string> Keys = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Core"] = "YTMG3-N6DKC-DKB77-7M9GH-8HVX7",
        ["CoreN"] = "4CPRK-NM3K3-X6XXQ-RXX86-WXCHW",
        ["CoreSingleLanguage"] = "BT79Q-G7N6G-PGBYW-4YWX6-6F4BT",
        ["Education"] = "YNMGQ-8RYV3-4PGQ3-C8XTP-7CFBY",
        ["EducationN"] = "84NGF-MHBT6-FXBX8-QWJK7-DRR8H",
        ["Professional"] = "VK7JG-NPHTM-C97JM-9MPGT-3V66T",
        ["ProfessionalN"] = "2B87N-8KFHP-DKV6R-Y2C8J-PKCKT",
        ["ProfessionalEducation"] = "8PTT6-RNW4C-6V7J2-C2D3X-MHBPB",
        ["ProfessionalEducationN"] = "GJTYN-HDMQY-FRR76-HVGC7-QPF8P",
        ["ProfessionalWorkstation"] = "DXG7C-N36C4-C4HTG-X4T3X-2YV77",
        ["ProfessionalWorkstationN"] = "WYPNQ-8C467-V2W6J-TX4WX-WT2RQ",
        ["Enterprise"] = "XGVPP-NMH47-7TTHJ-W3FW7-8HV2C",
        ["EnterpriseN"] = "WGGHN-J84D6-QYCPR-T7PJ7-X766F",
    };

    /// <summary>Chave genérica da edição (EDITIONID da imagem), ou nula se não houver.</summary>
    public static string? GenericKeyFor(string? editionId) =>
        editionId is not null && Keys.TryGetValue(editionId, out var key) ? key : null;

    /// <summary>Home (Core*) não ingressa em domínio nem hospeda Área de Trabalho Remota.</summary>
    public static bool IsHome(string? editionId) =>
        editionId?.StartsWith("Core", StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>Normaliza "xxxxx-xxxxx-xxxxx-xxxxx-xxxxx" (maiúsculas, sem espaços); nula se o formato for inválido.</summary>
    public static string? NormalizeProductKey(string? value)
    {
        var key = value?.Trim().ToUpperInvariant();
        return key is not null && KeyPattern().IsMatch(key) ? key : null;
    }

    [GeneratedRegex("^([A-Z0-9]{5}-){4}[A-Z0-9]{5}$", RegexOptions.CultureInvariant)]
    private static partial Regex KeyPattern();
}
