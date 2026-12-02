namespace WinForge.Core.Accounts;

/// <summary>Grupo local de destino. Scripts usam o SID, não o nome traduzido.</summary>
public enum LocalAccountGroup
{
    /// <summary>Usuários (S-1-5-32-545).</summary>
    Users = 0,

    /// <summary>Administradores (S-1-5-32-544).</summary>
    Administrators,
}
