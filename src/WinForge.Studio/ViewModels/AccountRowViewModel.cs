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
    private bool _requirePasswordChange = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PasswordMismatch))]
    private string _password = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PasswordMismatch))]
    private string _confirmPassword = string.Empty;

    public bool PasswordMismatch => ConfirmPassword.Length > 0 && !string.Equals(Password, ConfirmPassword, StringComparison.Ordinal);

    public static AccountRowViewModel From(LocalAccountDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return new AccountRowViewModel
        {
            UserName = definition.UserName,
            DisplayName = definition.DisplayName ?? string.Empty,
            Group = definition.Group == LocalAccountGroup.Administrators ? Groups[1] : Groups[0],
            RequirePasswordChange = definition.RequirePasswordChangeAtFirstLogon,
        };
    }

    public LocalAccountDefinition ToDefinition() => new(
        UserName,
        string.IsNullOrWhiteSpace(DisplayName) ? null : DisplayName.Trim(),
        Group.Id == nameof(LocalAccountGroup.Administrators) ? LocalAccountGroup.Administrators : LocalAccountGroup.Users,
        RequirePasswordChange);

    public override string ToString() => $"Conta '{UserName}'";
}
