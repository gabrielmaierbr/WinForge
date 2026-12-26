namespace WinForge.Core.Personalization;

/// <summary>
/// Ícone transparente que substitui a seta dos atalhos (sobreposição 29 do Explorer), como o Winhance faz:
/// arquivo próprio em <c>C:\Windows</c>, sem depender dos ícones do shell32.
/// </summary>
public static class BlankIcon
{
    public const string SettingId = "desktop.shortcutArrow";

    public const string FileName = "blank.ico";

    /// <summary>Valor gravado em <c>Explorer\Shell Icons\29</c>.</summary>
    public const string RegistryPath = @"C:\Windows\" + FileName;

    /// <summary>
    /// ICO com um PNG de 256×256 e alfa 1 em todos os pixels: invisível, mas não é "alfa zerado",
    /// que o Windows pode tratar como ícone sem transparência (quadrado preto).
    /// </summary>
    public const string Base64 =
        "AAABAAEAAAAAAAEAIACTAgAAFgAAAIlQTkcNChoKAAAADUlIRFIAAAEAAAABAAgGAAAAXHKoZgAAAlpJREFUeNrt1DEBAAAIgDDsX9oARnDHCnBQNcBbIoAB" +
        "AAYAGABgAIABAAYAGABgAIABAAYAGABgAIABAAYAGABgAIABAAYAGABgAIABAAYAGABgAIABAAYAGABgAIABAAYAGABgAIABAAYAGABgAGAAIoABAAYAGABg" +
        "AIABAAYAGABgAIABAAYAGABgAIABAAYAGABgAIABAAYAGABgAIABAAYAGABgAIABAAYAGABgAIABAAYAGABgAIABAAYAGABgAGAAgAEABgAYAGAAgAEABgAY" +
        "AGAAgAEABgAYAGAAgAEABgAYAGAAgAEABgAYAGAAgAEABgAYAGAAgAEABgAYAGAAgAEABgAYAGAAgAEABgAYAGAAYACAAQAGABgAYACAAQAGABgAYACAAQAG" +
        "ABgAYACAAQAGABgAYACAAQAGABgAYACAAQAGABgAYACAAQAGABgAYACAAQAGABgAYACAAQAGABgAYABgAIABAAYAGABgAIABAAYAGABgAIABAAYAGABgAIAB" +
        "AAYAGABgAIABAAYAGABgAIABAAYAGABgAIABAAYAGABgAIABAAYAGABgAIABAAYAGAAgABgAYACAAQAGABgAYACAAQAGABgAYACAAQAGABgAYACAAQAGABgA" +
        "YACAAQAGABgAYACAAQAGABgAYACAAQAGABgAYACAAQAGABgAYACAAQAGAAgABgAYAGAAgAEABgAYAGAAgAEABgAYAGAAgAEABgAYAGAAgAEABgAYAGAAgAEA" +
        "BgAYAGAAgAEABgAYAGAAgAEABgAYAGAAgAEABgBcC4pgABDrdBDhAAAAAElFTkSuQmCC";
}
