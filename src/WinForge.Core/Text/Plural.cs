using System.Globalization;

namespace WinForge.Core.Text;

/// <summary>
/// Contagens na interface: nunca "item(ns)" ou "atualização(ões)". Zero usa o texto próprio
/// (ex.: "Nenhuma atualização disponível"), um usa o singular e mais de um o plural.
/// </summary>
public static class Plural
{
    public static string Count(long count, string singular, string plural, string? none = null) => count switch
    {
        0 when none is not null => none,
        1 => "1 " + singular,
        _ => count.ToString(CultureInfo.InvariantCulture) + " " + plural,
    };
}
