namespace WinForge.Core.Accounts;

/// <summary>
/// Conta local predefinida. A senha não faz parte do modelo: é coletada de forma
/// transitória na exportação e nunca persistida (docs/06, ADR-0004).
/// </summary>
/// <param name="UserName">Nome de logon (até 20 caracteres).</param>
/// <param name="DisplayName">Nome de exibição opcional.</param>
/// <param name="Group">Grupo local.</param>
/// <param name="RequirePasswordChangeAtFirstLogon">
/// Senha temporária: exige troca no primeiro logon (ADR-0011). Só com senha preenchida; desmarcado por padrão.
/// </param>
public sealed record LocalAccountDefinition(
    string UserName,
    string? DisplayName = null,
    LocalAccountGroup Group = LocalAccountGroup.Users,
    bool RequirePasswordChangeAtFirstLogon = false);
