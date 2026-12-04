namespace WinForge.Core.Security;

/// <summary>SysMain (antigo Superfetch): pré-carrega na memória os programas mais usados.</summary>
public enum SysMainMode
{
    /// <summary>Não alterar (padrão do Windows: ligado).</summary>
    Preserve,

    Enable,

    Disable,

    /// <summary>Decide na instalação: ligado se houver HD, desligado se todos os discos forem SSD.</summary>
    ByDiskType,
}

/// <summary>Regra do SysMain pelo tipo de disco, como no Winhance.</summary>
public static class SysMainRules
{
    /// <summary>
    /// Ligado quando há algum HD (o pré-carregamento compensa o disco lento); desligado quando todos são SSD.
    /// Nulo quando o tipo de algum disco é desconhecido.
    /// </summary>
    public static bool? Recommended(IEnumerable<string?> mediaTypes)
    {
        ArgumentNullException.ThrowIfNull(mediaTypes);
        var list = mediaTypes.ToList();
        if (list.Count == 0)
        {
            return null;
        }

        if (list.Any(static m => string.Equals(m, "HDD", StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        return list.All(static m => string.Equals(m, "SSD", StringComparison.OrdinalIgnoreCase)) ? false : null;
    }

    public static string Label(SysMainMode mode) => mode switch
    {
        SysMainMode.Enable => "Ligado",
        SysMainMode.Disable => "Desligado",
        SysMainMode.ByDiskType => "Automático pelo tipo de disco (ligado com HD, desligado só com SSD)",
        _ => "Não alterar (padrão do Windows: ligado)",
    };
}
