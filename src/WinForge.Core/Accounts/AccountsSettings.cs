namespace WinForge.Core.Accounts;

/// <summary>Configuração de contas do projeto.</summary>
public sealed record AccountsSettings(
    AccountCreationMode Mode,
    IReadOnlyList<LocalAccountDefinition> Accounts)
{
    public const int MaxPredefinedAccounts = 5;

    public static AccountsSettings Default { get; } = new(AccountCreationMode.Interactive, []);

    /// <summary>Indica se a ISO gerada conterá senhas (ocultadas, não criptografadas).</summary>
    public bool StoresPasswordsInMedia => Mode == AccountCreationMode.Predefined && Accounts.Count > 0;
}
