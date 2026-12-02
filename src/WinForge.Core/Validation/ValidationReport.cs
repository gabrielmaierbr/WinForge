namespace WinForge.Core.Validation;

/// <summary>Conjunto imutável de problemas de validação.</summary>
public sealed class ValidationReport
{
    public static ValidationReport Empty { get; } = new([]);

    public ValidationReport(IEnumerable<ValidationIssue> issues)
    {
        ArgumentNullException.ThrowIfNull(issues);
        Issues = [.. issues];
    }

    public IReadOnlyList<ValidationIssue> Issues { get; }

    public bool HasErrors => Issues.Any(static i => i.IsError);

    public bool IsValid => !HasErrors;
}
