using WinForge.Core.Features;
using WinForge.Core.Project;
using WinForge.Core.Validation;

namespace WinForge.Core.Tests.Project;

public class ProjectValidatorTests
{
    private static IEnumerable<string> Codes(ValidationReport r) => r.Issues.Select(static i => i.Code);

    private static LocaleSettings PtBr(params string[] inputs) =>
        new(ChoiceMode.Custom, "pt-BR", inputs.Length == 0 ? ["0416:00010416"] : inputs, "pt-BR", "pt-BR");

    [Fact]
    public void Validate_NewProject_IsValid()
    {
        var report = ProjectValidator.Validate(new WinForgeProject());

        Assert.True(report.IsValid);
        Assert.Empty(report.Issues);
    }

    [Fact]
    public void NewProject_EverythingPreserveExceptRandomName()
    {
        var p = new WinForgeProject();

        Assert.Equal(ChoiceMode.Preserve, p.Locale.Mode);
        Assert.Equal(ComputerNameMode.Random, p.ComputerName.Mode);
        Assert.Equal(ChoiceMode.Preserve, p.TimeZone.Mode);
        Assert.Null(p.Target.Build);
    }

    [Fact]
    public void Validate_LocalePtBr_IsValid()
    {
        var report = ProjectValidator.Validate(new WinForgeProject { Locale = PtBr("0416:00010416", "en-US") });

        Assert.True(report.IsValid);
    }

    [Theory]
    [InlineData("0416:0001041", "locale.keyboard.invalid")]
    [InlineData("abnt2", "locale.keyboard.invalid")]
    public void Validate_InvalidKeyboard_ReturnsError(string input, string code)
    {
        Assert.Contains(code, Codes(ProjectValidator.Validate(new WinForgeProject { Locale = PtBr(input) })));
    }

    [Fact]
    public void Validate_FourKeyboards_ReturnsTooMany()
    {
        var locale = PtBr("0416:00010416", "0416:00000416", "0409:00000409", "en-US");

        Assert.Contains("locale.keyboard.tooMany", Codes(ProjectValidator.Validate(new WinForgeProject { Locale = locale })));
    }

    [Fact]
    public void Validate_DuplicateKeyboard_ReturnsError()
    {
        var locale = PtBr("0416:00010416", "0416:00010416");

        Assert.Contains("locale.keyboard.duplicate", Codes(ProjectValidator.Validate(new WinForgeProject { Locale = locale })));
    }

    [Fact]
    public void Validate_LocaleMissingLanguage_ReturnsError()
    {
        var locale = new LocaleSettings(ChoiceMode.Custom, null, ["0416:00010416"], "pt-BR", "pt-BR");

        Assert.Contains("locale.value.empty", Codes(ProjectValidator.Validate(new WinForgeProject { Locale = locale })));
    }

    [Theory]
    [InlineData("PC-001")]
    [InlineData("DESKTOP-ZFAH8Z2")]
    [InlineData("financeiro01")]
    public void Validate_ValidComputerName_IsValid(string name)
    {
        var project = new WinForgeProject { ComputerName = new(ComputerNameMode.Manual, name) };

        Assert.True(ProjectValidator.Validate(project).IsValid);
    }

    [Theory]
    [InlineData("", "computer.name.empty")]
    [InlineData("NOME-MUITO-GRANDE-01", "computer.name.tooLong")]
    [InlineData("PC_001", "computer.name.invalidChars")]
    [InlineData("Estação", "computer.name.invalidChars")]
    [InlineData("-PC01", "computer.name.hyphenEdge")]
    [InlineData("123456", "computer.name.numeric")]
    public void Validate_InvalidComputerName_ReturnsError(string name, string code)
    {
        var project = new WinForgeProject { ComputerName = new(ComputerNameMode.Manual, name) };

        Assert.Contains(code, Codes(ProjectValidator.Validate(project)));
    }

    [Fact]
    public void Validate_RandomComputerName_IgnoresName()
    {
        var project = new WinForgeProject { ComputerName = new(ComputerNameMode.Random, null) };

        Assert.True(ProjectValidator.Validate(project).IsValid);
    }

    [Fact]
    public void Validate_WindowsTimeZone_IsValid()
    {
        var project = new WinForgeProject { TimeZone = new(ChoiceMode.Custom, "E. South America Standard Time") };

        Assert.True(ProjectValidator.Validate(project).IsValid);
    }

    [Theory]
    [InlineData("America/Sao_Paulo")]
    [InlineData("Horário de Brasília")]
    public void Validate_NonWindowsTimeZone_ReturnsError(string id)
    {
        var project = new WinForgeProject { TimeZone = new(ChoiceMode.Custom, id) };

        Assert.Contains("computer.timeZone.unknown", Codes(ProjectValidator.Validate(project)));
    }

    [Fact]
    public void Validate_UnknownSchemaVersion_ReturnsError()
    {
        var project = new WinForgeProject { SchemaVersion = 2 };

        Assert.Contains("project.schemaVersion", Codes(ProjectValidator.Validate(project)));
    }
}
