namespace WinForge.Unattend.Security;

/// <summary>
/// Tipo de campo de senha do arquivo de resposta. Define o sufixo usado pelo
/// Windows Setup ao ocultar o valor (formato "Hide Sensitive Data" do Windows SIM).
/// </summary>
public enum UnattendPasswordKind
{
    /// <summary><c>UserAccounts/LocalAccounts/LocalAccount/Password</c> e <c>AutoLogon/Password</c>.</summary>
    Password,

    /// <summary><c>UserAccounts/AdministratorPassword</c>.</summary>
    AdministratorPassword,
}
