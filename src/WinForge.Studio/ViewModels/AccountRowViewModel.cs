using CommunityToolkit.Mvvm.ComponentModel;
using WinForge.Core.Accounts;
using WinForge.Core.Catalogs;

namespace WinForge.Studio.ViewModels;

/// <summary>
/// Linha de conta local. Senha e confirmação ficam só em memória (nunca no projeto,
/// em log ou em <see cref="ToString"/>).
/// </summary>
public sealed partial class AccountRowViewModel : ObservableObject
{
    public static IReadOnlyList<CatalogOption> Groups { get; } =
    [
        new(nameof(LocalAccountGroup.Users), "Usuários"),
        new(nameof(LocalAccountGroup.Administrators), "Administradores"),
    ];

    [ObservableProperty]
    private string _userName = string.Empty;

    [ObservableProperty]
    private string _displayName = string.Empty;

    [ObservableProperty]
    private CatalogOption _group = Groups[0];

    [ObservableProperty]
    private bool _requirePasswordChange;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PasswordMismatch), nameof(HasPassword))]
    private string _password = string.Empty;

    /// <summary>Primeira conta: sempre Administrador (grupo travado).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanChooseGroup))]
    private bool _isFirst;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PasswordMismatch))]
    private string _confirmPassword = string.Empty;

    /// <summary>Senha em branco é permitida; aí não há o que trocar no primeiro logon.</summary>
    public bool HasPassword => Password.Length > 0;

    public bool CanChooseGroup => !IsFirst;

    partial void OnUserNameChanged(string value)
    {
        var clean = AccountsValidator.SanitizeUserName(value);
        if (!string.Equals(clean, value, StringComparison.Ordinal))
        {
            UserName = clean;
        }
    }

    partial void OnPasswordChanged(string value)
    {
        if (value.Length == 0)
        {
            RequirePasswordChange = false;
        }
    }

    partial void OnIsFirstChanged(bool value)
    {
        if (value)
        {
            Group = Groups[1];
        }
    }

    public bool PasswordMismatch => ConfirmPassword.Length > 0 && !string.Equals(Password, ConfirmPassword, StringComparison.Ordinal);

    public static AccountRowViewModel From(LocalAccountDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return new AccountRowViewModel
        {
            UserName = definition.UserName,
            DisplayName = definition.DisplayName ?? string.Empty,
            Group = definition.Group == LocalAccountGroup.Administrators ? Groups[1] : Groups[0],
            // Senhas não são salvas no projeto: a linha volta sem senha, então sem troca obrigatória.
        };
    }

    public LocalAccountDefinition ToDefinition() => new(
        UserName,
        string.IsNullOrWhiteSpace(DisplayName) ? null : DisplayName.Trim(),
        Group.Id == nameof(LocalAccountGroup.Administrators) ? LocalAccountGroup.Administrators : LocalAccountGroup.Users,
        RequirePasswordChange && HasPassword);

    public override string ToString() => $"Conta '{UserName}'";
}
