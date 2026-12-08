using System.Buffers;
using WinForge.Core.Validation;

namespace WinForge.Core.Accounts;

/// <summary>
/// Valida a configuração de contas (docs/01 §4.4.3, ADR-0011). Não valida senhas:
/// elas não fazem parte do modelo persistido.
/// </summary>
public static class AccountsValidator
{
    public const int MaxUserNameLength = 20;
    public const int MaxDisplayNameLength = 256;

    private const string Field = "accounts";

    private static readonly SearchValues<char> InvalidUserNameChars =
        SearchValues.Create("\"/\\[]:;|=,+*?<>@");

    /// <summary>Contas internas do Windows (nomes em inglês e pt-BR).</summary>
    private static readonly HashSet<string> ReservedUserNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Administrator", "Administrador", "Guest", "Convidado",
        "DefaultAccount", "WDAGUtilityAccount", "SYSTEM", "LocalService", "NetworkService",
    };

    /// <summary>
    /// Nome de usuário só com letras sem acento, números, ponto, hífen e sublinhado:
    /// acentos viram a letra base ("João" → "Joao"); espaços e símbolos somem.
    /// </summary>
    public static string SanitizeUserName(string? name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return string.Empty;
        }

        var sb = new System.Text.StringBuilder(name.Length);
        foreach (var c in name.Normalize(System.Text.NormalizationForm.FormD))
        {
            if (char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_')
            {
                sb.Append(c);
            }
        }

        return sb.Length > MaxUserNameLength ? sb.ToString(0, MaxUserNameLength) : sb.ToString();
    }

    public static ValidationReport Validate(AccountsSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var issues = new List<ValidationIssue>();

        if (settings.Mode != AccountCreationMode.Predefined)
        {
            if (settings.Accounts.Count > 0)
            {
                issues.Add(Error("accounts.mode.unexpectedAccounts",
                    "Contas predefinidas só são usadas no modo 'Contas locais predefinidas'."));
            }

            return new ValidationReport(issues);
        }

        if (settings.Accounts.Count == 0)
        {
            issues.Add(Error("accounts.predefined.empty", "Adicione pelo menos uma conta local."));
            return new ValidationReport(issues);
        }

        if (settings.Accounts.Count > AccountsSettings.MaxPredefinedAccounts)
        {
            issues.Add(Error("accounts.predefined.tooMany",
                $"No máximo {AccountsSettings.MaxPredefinedAccounts} contas locais."));
        }

        if (settings.Accounts[0].Group != LocalAccountGroup.Administrators)
        {
            issues.Add(Error("accounts.firstNotAdministrator",
                "O primeiro usuário precisa ser Administrador."));
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < settings.Accounts.Count; i++)
        {
            var account = settings.Accounts[i];
            var field = $"{Field}[{i}]";
            ValidateUserName(account.UserName, field, issues);

            if (!string.IsNullOrWhiteSpace(account.UserName) && !seen.Add(account.UserName.Trim()))
            {
                issues.Add(Error("accounts.name.duplicate", $"Nome de usuário repetido: '{account.UserName}'.", field));
            }

            if (account.DisplayName is { Length: > MaxDisplayNameLength })
            {
                issues.Add(Error("accounts.displayName.tooLong",
                    $"Nome de exibição com mais de {MaxDisplayNameLength} caracteres.", field));
            }
        }

        return new ValidationReport(issues);
    }

    /// <summary>Problemas de um nome de usuário local (vazio = válido). Usado também no Setup Center.</summary>
    public static IReadOnlyList<string> CheckUserName(string? name)
    {
        var issues = new List<ValidationIssue>();
        ValidateUserName(name, Field, issues);
        return [.. issues.Select(static i => i.Message)];
    }

    private static void ValidateUserName(string? name, string field, List<ValidationIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            issues.Add(Error("accounts.name.empty", "Informe o nome de usuário.", field));
            return;
        }

        if (name.Length > MaxUserNameLength)
        {
            issues.Add(Error("accounts.name.tooLong", $"Nome de usuário com mais de {MaxUserNameLength} caracteres.", field));
        }

        if (name.AsSpan().ContainsAny(InvalidUserNameChars) || name.Any(char.IsControl))
        {
            issues.Add(Error("accounts.name.invalidChars",
                "O nome não pode conter \" / \\ [ ] : ; | = , + * ? < > @ nem caracteres de controle.", field));
        }

        if (name.All(static c => c is '.' or ' '))
        {
            issues.Add(Error("accounts.name.onlyDotsOrSpaces", "O nome não pode ter só pontos ou espaços.", field));
        }
        else if (name != name.Trim())
        {
            issues.Add(Error("accounts.name.surroundingSpaces", "Remova espaços no início ou no fim do nome.", field));
        }

        if (ReservedUserNames.Contains(name.Trim()))
        {
            issues.Add(Error("accounts.name.reserved", $"'{name}' é uma conta interna do Windows.", field));
        }
    }

    private static ValidationIssue Error(string code, string message, string field = Field) =>
        new(code, field, message, ValidationSeverity.Error);
}
