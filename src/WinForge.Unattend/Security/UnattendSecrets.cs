namespace WinForge.Unattend.Security;

/// <summary>
/// Segredos transitórios fornecidos apenas no momento da compilação/exportação.
/// Nunca serializar nem registrar em log. <see cref="ToString"/> é redigido.
/// </summary>
public sealed class UnattendSecrets
{
    private readonly Dictionary<string, string> _localAccountPasswords;

    public UnattendSecrets(IReadOnlyDictionary<string, string>? localAccountPasswords = null, string? domainJoinPassword = null)
    {
        DomainJoinPassword = string.IsNullOrEmpty(domainJoinPassword) ? null : domainJoinPassword;
        _localAccountPasswords = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (localAccountPasswords is not null)
        {
            foreach (var (user, password) in localAccountPasswords)
            {
                _localAccountPasswords[user] = password;
            }
        }
    }

    public static UnattendSecrets None { get; } = new();

    /// <summary>Senha da conta usada para ingressar no domínio durante a instalação.</summary>
    public string? DomainJoinPassword { get; }

    public bool TryGetLocalAccountPassword(string userName, out string password) =>
        _localAccountPasswords.TryGetValue(userName, out password!);

    public override string ToString() => "[segredos redigidos]";
}
