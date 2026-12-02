namespace WinForge.Core.Validation;

/// <summary>
/// Problema de validação com código estável. A mensagem nunca deve conter segredos.
/// </summary>
/// <param name="Code">Código estável, por exemplo <c>computer.name.tooLong</c>.</param>
/// <param name="Field">Campo ou ID de recurso afetado.</param>
/// <param name="Message">Mensagem legível (já localizada pela camada de UI quando aplicável).</param>
/// <param name="Severity">Gravidade.</param>
/// <param name="SuggestedAction">Ação sugerida opcional.</param>
public sealed record ValidationIssue(
    string Code,
    string Field,
    string Message,
    ValidationSeverity Severity,
    string? SuggestedAction = null)
{
    public bool IsError => Severity == ValidationSeverity.Error;
}
