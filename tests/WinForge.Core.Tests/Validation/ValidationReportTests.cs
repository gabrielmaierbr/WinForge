using WinForge.Core.Validation;

namespace WinForge.Core.Tests.Validation;

public class ValidationReportTests
{
    [Fact]
    public void Empty_IsValid()
    {
        Assert.True(ValidationReport.Empty.IsValid);
        Assert.Empty(ValidationReport.Empty.Issues);
    }

    [Fact]
    public void Constructor_OnlyWarnings_IsValid()
    {
        var report = new ValidationReport([
            new ValidationIssue("x.warn", "x", "aviso", ValidationSeverity.Warning),
        ]);

        Assert.True(report.IsValid);
    }

    [Fact]
    public void Constructor_WithError_HasErrors()
    {
        var report = new ValidationReport([
            new ValidationIssue("x.warn", "x", "aviso", ValidationSeverity.Warning),
            new ValidationIssue("x.err", "x", "erro", ValidationSeverity.Error),
        ]);

        Assert.True(report.HasErrors);
        Assert.False(report.IsValid);
    }
}
