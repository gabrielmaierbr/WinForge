namespace WinForge.Unattend.Personalization;

public enum RegistryHive
{
    /// <summary>Perfil padrão (C:\Users\Default\NTUSER.DAT) — vale para todo usuário criado depois.</summary>
    DefaultUser,

    /// <summary>HKEY_LOCAL_MACHINE.</summary>
    Machine,

    /// <summary>HKEY_USERS\.DEFAULT — tela de logon.</summary>
    LogonScreen,

    /// <summary>
    /// HKCU de cada usuário, no primeiro logon dele (RunOnce do perfil padrão, como o UserOnce do
    /// unattend-generator). Para valores que o Windows reescreve ao criar o perfil (tema claro/escuro) ou
    /// que moram no UsrClass.dat (<c>Software\Classes</c>: menu clássico, galeria), onde o perfil padrão não chega.
    /// </summary>
    CurrentUser,
}
