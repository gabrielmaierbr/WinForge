using System.Text;

namespace WinForge.Core.Project;

public enum WifiMode
{
    /// <summary>Não altera nada: o Windows oferece a escolha da rede durante a instalação.</summary>
    Default,

    /// <summary>O Windows pula a tela de Wi-Fi (HideWirelessSetupInOOBE).</summary>
    Skip,

    /// <summary>Rede definida agora: perfil WLAN adicionado no specialize.</summary>
    Configure,
}

public enum WifiAuthentication
{
    Wpa2Personal,
    Wpa3Personal,
    Open,
}

/// <summary>Wi-Fi da instalação. A senha da rede nunca fica no projeto: só em memória até gerar a ISO.</summary>
public sealed record WifiSettings(
    WifiMode Mode,
    string? Ssid = null,
    WifiAuthentication Authentication = WifiAuthentication.Wpa2Personal,
    bool Hidden = false)
{
    /// <summary>Limite do SSID (32 bytes em UTF-8).</summary>
    public const int MaxSsidBytes = 32;

    public static WifiSettings Default { get; } = new(WifiMode.Default);

    [System.Text.Json.Serialization.JsonIgnore]
    public bool NeedsPassword => Mode == WifiMode.Configure && Authentication != WifiAuthentication.Open;

    /// <summary>Problemas da senha da rede (WPA: 8 a 63 caracteres ou 64 hexadecimais). Vazio = válida.</summary>
    public static string? CheckPassword(string? password)
    {
        if (string.IsNullOrEmpty(password))
        {
            return "Informe a senha do Wi-Fi.";
        }

        if (password.Length == 64 && password.All(Uri.IsHexDigit))
        {
            return null;
        }

        return password.Length is < 8 or > 63 || password.Any(static c => c < ' ' || c > '~')
            ? "A senha do Wi-Fi precisa ter de 8 a 63 caracteres (letras, números e símbolos comuns)."
            : null;
    }

    public static int SsidBytes(string? ssid) => Encoding.UTF8.GetByteCount(ssid ?? string.Empty);
}
