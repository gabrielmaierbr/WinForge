namespace WinForge.Unattend.Personalization;

public enum RegistryValueKind
{
    DWord,
    /// <summary>REG_SZ.</summary>
    Text,
    /// <summary>REG_EXPAND_SZ (variáveis como %SystemRoot% expandidas pelo Windows).</summary>
    ExpandText,
}
