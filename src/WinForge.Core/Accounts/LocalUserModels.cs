namespace WinForge.Core.Accounts;

/// <summary>Usuário local deste computador (somente leitura).</summary>
/// <param name="IsBuiltInAdministrator">Conta Administrador interna (RID 500): não é excluída pelo WinForge.</param>
public sealed record LocalUserInfo(string Name, string? FullName, bool Enabled, bool IsAdministrator, bool IsBuiltInAdministrator, bool IsCurrentUser)
{
    /// <summary>O usuário conectado e a conta interna nunca são excluídos.</summary>
    public bool CanBeDeleted => !IsCurrentUser && !IsBuiltInAdministrator;

    /// <summary>O usuário conectado não troca o próprio nível de acesso.</summary>
    public bool CanChangeAdministrator => !IsCurrentUser;

    public bool CanBePromoted => CanChangeAdministrator && !IsAdministrator;

    public bool CanBeDemoted => CanChangeAdministrator && IsAdministrator;
}

/// <summary>
/// Regras de segurança do painel de usuários: nunca deixar o computador sem administrador ativo,
/// nunca excluir nem rebaixar o usuário conectado ou a conta interna (docs/05, módulos posteriores).
/// </summary>
public static class LocalUserRules
{
    public static string? CanRemoveAdministrator(IReadOnlyList<LocalUserInfo> users, LocalUserInfo user)
    {
        ArgumentNullException.ThrowIfNull(users);
        ArgumentNullException.ThrowIfNull(user);
        if (user.IsCurrentUser)
        {
            return "Não é possível remover o administrador do usuário conectado.";
        }

        return LastEnabledAdmin(users, user) ? "É o último administrador ativo do computador." : null;
    }

    public static string? CanDelete(IReadOnlyList<LocalUserInfo> users, LocalUserInfo user)
    {
        ArgumentNullException.ThrowIfNull(users);
        ArgumentNullException.ThrowIfNull(user);
        if (user.IsCurrentUser)
        {
            return "Não é possível excluir o usuário conectado.";
        }

        if (user.IsBuiltInAdministrator)
        {
            return "A conta Administrador interna do Windows não é excluída.";
        }

        return user.IsAdministrator && LastEnabledAdmin(users, user) ? "É o último administrador ativo do computador." : null;
    }

    public static IReadOnlyList<string> ValidateNew(IReadOnlyList<LocalUserInfo> users, string? name, string? password, string? confirm)
    {
        ArgumentNullException.ThrowIfNull(users);
        var errors = new List<string>(AccountsValidator.CheckUserName(name));
        if (errors.Count == 0 && users.Any(u => string.Equals(u.Name, name!.Trim(), StringComparison.OrdinalIgnoreCase)))
        {
            errors.Add("Já existe um usuário com esse nome.");
        }

        if (string.IsNullOrEmpty(password))
        {
            errors.Add("Informe a senha.");
        }
        else if (password != confirm)
        {
            errors.Add("A confirmação não confere com a senha.");
        }

        return errors;
    }

    private static bool LastEnabledAdmin(IReadOnlyList<LocalUserInfo> users, LocalUserInfo user) =>
        user.Enabled && user.IsAdministrator
        && !users.Any(u => u.Enabled && u.IsAdministrator && !string.Equals(u.Name, user.Name, StringComparison.OrdinalIgnoreCase));
}
