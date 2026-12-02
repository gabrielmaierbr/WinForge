namespace WinForge.Unattend.Personalization;

public enum RegistryHive
{
    /// <summary>Perfil padrão (C:\Users\Default\NTUSER.DAT) — vale para todo usuário criado depois.</summary>
    DefaultUser,

    /// <summary>HKEY_LOCAL_MACHINE.</summary>
    Machine,

    /// <summary>HKEY_USERS\.DEFAULT — tela de logon.</summary>
    LogonScreen,
}
