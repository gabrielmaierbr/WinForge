using System.Text;

namespace WinForge.Unattend.Security;

/// <summary>
/// Oculta senhas no <c>autounattend.xml</c> final (ADR-0004):
/// <c>Value = Base64(UTF-16LE(senha + sufixo))</c> com <c>PlainText=false</c>.
/// Isto é ocultação reconhecida pelo Windows Setup, não criptografia.
/// A senha nunca é alterada, truncada ou filtrada.
/// </summary>
public static class UnattendPasswordEncoder
{
    /// <summary>Valor do elemento <c>PlainText</c> quando a senha está ocultada.</summary>
    public const string PlainTextValue = "false";

    public static string Encode(string password, UnattendPasswordKind kind)
    {
        ArgumentNullException.ThrowIfNull(password);
        return Convert.ToBase64String(Encoding.Unicode.GetBytes(password + Suffix(kind)));
    }

    /// <summary>
    /// Decodifica um valor ocultado. Usado em testes e na importação de XML existente;
    /// o resultado nunca deve ser registrado em log.
    /// </summary>
    public static bool TryDecode(string encoded, UnattendPasswordKind kind, out string password)
    {
        password = string.Empty;
        if (string.IsNullOrEmpty(encoded))
        {
            return false;
        }

        string text;
        try
        {
            text = Encoding.Unicode.GetString(Convert.FromBase64String(encoded));
        }
        catch (FormatException)
        {
            return false;
        }

        var suffix = Suffix(kind);
        if (!text.EndsWith(suffix, StringComparison.Ordinal))
        {
            return false;
        }

        password = text[..^suffix.Length];
        return true;
    }

    private static string Suffix(UnattendPasswordKind kind) => kind switch
    {
        UnattendPasswordKind.Password => "Password",
        UnattendPasswordKind.AdministratorPassword => "AdministratorPassword",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };
}
