namespace WinForge.Unattend.Personalization;

/// <summary>Um valor de registro a gravar. <see cref="Name"/> vazio = valor padrão da chave.</summary>
public sealed record RegistryEdit(
    string SettingId,
    RegistryHive Hive,
    string Key,
    string Name,
    RegistryValueKind Kind,
    string Value);
