using WinForge.Core.Images;

namespace WinForge.Core.Licensing;

/// <summary>
/// Chave do Windows gravada pelo fabricante no firmware (tabela ACPI MSDM). Só o final fica guardado:
/// a chave inteira nunca aparece na tela, em logs nem em relatórios.
/// </summary>
/// <param name="LastCharacters">Últimos 5 caracteres (como o próprio Windows mostra), ou nulo sem chave.</param>
/// <param name="EditionId">Edição da chave no formato do registro (Core, Professional…), quando o Windows informa.</param>
public sealed record OemKeyInfo(string? LastCharacters, string? EditionId)
{
    public static OemKeyInfo None { get; } = new(null, null);

    public bool Present => LastCharacters is not null;
}

public static class OemKeyRules
{
    /// <summary>
    /// Monta o resultado a partir da chave e da descrição do Windows (ex.: "[4.0] Professional OEM:DM").
    /// A chave inteira é descartada aqui.
    /// </summary>
    public static OemKeyInfo From(string? key, string? description)
    {
        var normalized = WindowsEditionKeys.NormalizeProductKey(key);
        return normalized is null ? OemKeyInfo.None : new OemKeyInfo(normalized[^5..], EditionIdFrom(description));
    }

    /// <summary>"[4.0] CoreSingleLanguage OEM:DM" → "CoreSingleLanguage".</summary>
    public static string? EditionIdFrom(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return null;
        }

        var text = description.Trim();
        var close = text.IndexOf(']', StringComparison.Ordinal);
        if (close >= 0)
        {
            text = text[(close + 1)..].Trim();
        }

        var space = text.IndexOf(' ', StringComparison.Ordinal);
        var id = space > 0 ? text[..space] : text;
        return id.Length is > 0 and <= 40 && id.All(char.IsAsciiLetterOrDigit) ? id : null;
    }

    /// <summary>Nome da edição para a tela (EditionID do registro ou da chave).</summary>
    public static string EditionName(string? editionId) => editionId switch
    {
        "Core" => "Home",
        "CoreSingleLanguage" => "Home Single Language",
        "CoreCountrySpecific" => "Home China",
        "CoreN" => "Home N",
        "Professional" => "Pro",
        "ProfessionalN" => "Pro N",
        "ProfessionalWorkstation" => "Pro for Workstations",
        "ProfessionalEducation" => "Pro Education",
        "Education" => "Education",
        "Enterprise" => "Enterprise",
        null or "" => "edição não informada",
        _ => editionId,
    };

    /// <summary>Texto curto: "Windows Pro · final 3V66T" ou "Nenhuma chave na placa-mãe".</summary>
    public static string Describe(OemKeyInfo key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return key.Present
            ? key.EditionId is null ? $"Chave encontrada · final {key.LastCharacters}" : $"Windows {EditionName(key.EditionId)} · final {key.LastCharacters}"
            : "Nenhuma chave na placa-mãe";
    }

    /// <summary>
    /// Aviso quando a edição instalada não é a da chave: o Windows só ativa sozinho com a mesma edição.
    /// Nulo quando bate, quando não há chave ou quando falta informação.
    /// </summary>
    public static string? Mismatch(OemKeyInfo key, string? installedEditionId)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (!key.Present || key.EditionId is null || string.IsNullOrWhiteSpace(installedEditionId)
            || string.Equals(key.EditionId, installedEditionId, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return $"A chave da placa-mãe é do Windows {EditionName(key.EditionId)}, mas está instalado o Windows {EditionName(installedEditionId)}. "
            + "Com edições diferentes o Windows não ativa sozinho.";
    }

    /// <summary>Orientação antes de formatar, conforme haja chave de fábrica e a edição instalada agora.</summary>
    public static string Advice(OemKeyInfo key, string? installedEditionId)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (key.Present)
        {
            return key.EditionId is null
                ? "Instale a mesma edição que veio de fábrica: o Windows ativa sozinho pela internet, sem digitar a chave."
                : $"Instale o Windows {EditionName(key.EditionId)} na formatação: ele ativa sozinho pela internet, sem digitar a chave.";
        }

        return string.IsNullOrWhiteSpace(installedEditionId)
            ? "Sem chave de fábrica: a ativação depende de uma licença digital ou de outra chave."
            : $"Sem chave de fábrica. Se este Windows está ativado, a licença digital volta sozinha ao instalar a mesma edição (Windows {EditionName(installedEditionId)}).";
    }
}
