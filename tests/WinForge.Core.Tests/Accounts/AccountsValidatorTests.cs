using WinForge.Core.Accounts;
using WinForge.Core.Validation;

namespace WinForge.Core.Tests.Accounts;

public class AccountsValidatorTests
{
    private static AccountsSettings Predefined(params LocalAccountDefinition[] accounts) =>
        new(AccountCreationMode.Predefined, accounts);

    private static LocalAccountDefinition Admin(string name = "tecnico") =>
        new(name, Group: LocalAccountGroup.Administrators);

    private static IEnumerable<string> Codes(ValidationReport report) => report.Issues.Select(static i => i.Code);

    [Fact]
    public void Validate_Default_IsValidAndStoresNoPassword()
    {
        var report = AccountsValidator.Validate(AccountsSettings.Default);

        Assert.True(report.IsValid);
        Assert.Empty(report.Issues);
        Assert.False(AccountsSettings.Default.StoresPasswordsInMedia);
    }

    [Theory]
    [InlineData(AccountCreationMode.Interactive)]
    [InlineData(AccountCreationMode.OfflineInteractive)]
    public void Validate_NonPredefinedWithAccounts_ReturnsError(AccountCreationMode mode)
    {
        var report = AccountsValidator.Validate(new AccountsSettings(mode, [Admin()]));

        Assert.Contains("accounts.mode.unexpectedAccounts", Codes(report));
    }

    [Fact]
    public void Validate_PredefinedWithOneAdmin_IsValidAndStoresPassword()
    {
        var settings = Predefined(Admin(), new LocalAccountDefinition("joao.silva", "João Silva"));

        var report = AccountsValidator.Validate(settings);

        Assert.True(report.IsValid);
        Assert.Empty(report.Issues);
        Assert.True(settings.StoresPasswordsInMedia);
    }

    [Fact]
    public void NewAccount_SemTrocaDeSenhaPorPadrao()
    {
        Assert.False(new LocalAccountDefinition("x").RequirePasswordChangeAtFirstLogon);
    }

    [Fact]
    public void Validate_PredefinedEmpty_ReturnsError()
    {
        Assert.Contains("accounts.predefined.empty", Codes(AccountsValidator.Validate(Predefined())));
    }

    [Fact]
    public void Validate_SixAccounts_ReturnsTooMany()
    {
        var accounts = Enumerable.Range(1, 6).Select(i => Admin($"user{i}")).ToArray();

        Assert.Contains("accounts.predefined.tooMany", Codes(AccountsValidator.Validate(Predefined(accounts))));
    }

    [Fact]
    public void Validate_PrimeiroNaoAdministrador_ReturnsError()
    {
        var report = AccountsValidator.Validate(Predefined(new LocalAccountDefinition("usuario"), Admin()));

        Assert.Contains("accounts.firstNotAdministrator", Codes(report));
    }

    [Fact]
    public void Validate_DuplicateNamesIgnoringCase_ReturnsError()
    {
        var report = AccountsValidator.Validate(Predefined(Admin("Tecnico"), Admin("TECNICO")));

        Assert.Contains("accounts.name.duplicate", Codes(report));
    }

    [Theory]
    [InlineData("", "accounts.name.empty")]
    [InlineData("nome-com-mais-de-vinte-c", "accounts.name.tooLong")]
    [InlineData("joao@empresa", "accounts.name.invalidChars")]
    [InlineData("a/b", "accounts.name.invalidChars")]
    [InlineData("...", "accounts.name.onlyDotsOrSpaces")]
    [InlineData(" joao", "accounts.name.surroundingSpaces")]
    [InlineData("Administrator", "accounts.name.reserved")]
    [InlineData("convidado", "accounts.name.reserved")]
    public void Validate_InvalidUserName_ReturnsExpectedCode(string name, string expectedCode)
    {
        var report = AccountsValidator.Validate(Predefined(Admin(), new LocalAccountDefinition(name)));

        Assert.Contains(expectedCode, Codes(report));
        Assert.False(report.IsValid);
    }

    [Theory]
    [InlineData("José")]
    [InlineData("ti.suporte")]
    [InlineData("user_01")]
    [InlineData("Técnico TI")]
    public void Validate_ValidUserName_HasNoNameErrors(string name)
    {
        var report = AccountsValidator.Validate(Predefined(Admin(name)));

        Assert.True(report.IsValid);
    }

    [Fact]
    public void Validate_PasswordChangeDisabled_SemAviso()
    {
        var account = new LocalAccountDefinition("tecnico", Group: LocalAccountGroup.Administrators,
            RequirePasswordChangeAtFirstLogon: false);

        Assert.Empty(AccountsValidator.Validate(Predefined(account)).Issues);
    }

    [Theory]
    [InlineData("João Silva", "JoaoSilva")]
    [InlineData("técnico.ti", "tecnico.ti")]
    [InlineData("a@b#c$ d_e-f", "abcd_e-f")]
    [InlineData("Ação123456789012345678", "Acao1234567890123456")]
    [InlineData(null, "")]
    public void SanitizeUserName_AccentsSpacesSymbols_KeepsLettersDigits(string? input, string expected)
    {
        Assert.Equal(expected, AccountsValidator.SanitizeUserName(input));
    }
}
