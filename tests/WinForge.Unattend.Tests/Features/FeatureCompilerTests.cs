using System.Xml.Linq;
using WinForge.Core.Accounts;
using WinForge.Core.Features;
using WinForge.Core.Project;
using WinForge.Unattend.Features;
using WinForge.Unattend.Security;
using WinForge.Unattend.Tests.Fixtures;
using WinForge.Unattend.Xml;
using static WinForge.Unattend.Xml.UnattendNames;

namespace WinForge.Unattend.Tests.Features;

public class FeatureCompilerTests
{
    private static readonly FeatureCompiler Compiler = FeatureCompiler.CreateDefault();

    private static LocaleSettings PtBr => new(ChoiceMode.Custom, "pt-BR", ["0416:00010416", "0409:00000409"], "pt-BR", "pt-BR");

    private static XElement Component(UnattendDocument doc, string pass, string name) =>
        ComponentLocator.Find(doc, pass, name, "amd64") ?? throw new Xunit.Sdk.XunitException($"{pass}/{name} ausente");

    private static string? Value(XElement component, params string[] path)
    {
        var e = component;
        foreach (var p in path)
        {
            e = e.Element(U(p));
            if (e is null)
            {
                return null;
            }
        }

        return e.Value;
    }

    [Fact]
    public void Compile_AllPreserveOnImported_LeavesDocumentUnchanged()
    {
        var source = UnattendReader.Parse(Samples.ImportedWithExtensions);

        // Tudo em Preservar (inclusive o nome, que num projeto novo vem como Aleatório).
        var result = Compiler.Compile(source, new WinForgeProject { ComputerName = ComputerNameSettings.Preserve });

        Assert.True(result.Succeeded);
        // Única adição fixa: aceitar os termos de licença (windowsPE) e esconder a página deles (oobeSystem).
        var root = new XElement(result.Document!.Xml.Root!);
        var eula = root.Elements(U("settings"))
            .Where(static s => (string?)s.Attribute("pass") is Passes.WindowsPE or Passes.OobeSystem)
            .ToList();
        Assert.Equal(["AcceptEula", "HideEULAPage"],
            eula.SelectMany(static s => s.Descendants().Where(static d => !d.HasElements)).Select(static d => d.Name.LocalName).Order());
        eula.ForEach(static s => s.Remove());
        Assert.True(XNode.DeepEquals(source.Xml.Root, root));
    }

    [Fact]
    public void Compile_NeverMutatesSource()
    {
        var source = UnattendReader.Parse(Samples.ImportedWithExtensions);
        var before = new XDocument(source.Xml);

        Compiler.Compile(source, new WinForgeProject { ComputerName = new(ComputerNameMode.Manual, "NOVO-01") });

        Assert.True(XNode.DeepEquals(before.Root, source.Xml.Root));
    }

    [Fact]
    public void Compile_Locale_WritesWindowsPeAndOobe()
    {
        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), new WinForgeProject { Locale = PtBr });

        Assert.True(result.Succeeded);
        var pe = Component(result.Document!, Passes.WindowsPE, Components.InternationalCoreWinPE);
        Assert.Equal("pt-BR", Value(pe, "SetupUILanguage", "UILanguage"));
        // Teclado dos EUA com o idioma do Windows: não instala o inglês como idioma extra.
        Assert.Equal("0416:00010416;0416:00000409", Value(pe, "InputLocale"));
        Assert.Equal("pt-BR", Value(pe, "UserLocale"));

        var oobe = Component(result.Document!, Passes.OobeSystem, Components.InternationalCore);
        Assert.Equal("pt-BR", Value(oobe, "UILanguage"));
        Assert.Null(Value(oobe, "SetupUILanguage", "UILanguage"));
    }

    [Fact]
    public void Compile_ManualComputerName_ReplacesImportedValueAndKeepsOthers()
    {
        var source = UnattendReader.Parse(Samples.ImportedWithExtensions);
        var project = new WinForgeProject
        {
            ComputerName = new(ComputerNameMode.Manual, "fin-01"),
            TimeZone = new(ChoiceMode.Custom, "E. South America Standard Time"),
        };

        var result = Compiler.Compile(source, project);

        var shell = Component(result.Document!, Passes.Specialize, Components.ShellSetup);
        Assert.Equal("fin-01", Value(shell, "ComputerName"));
        Assert.Equal("E. South America Standard Time", Value(shell, "TimeZone"));
        Assert.NotNull(ComponentLocator.Find(result.Document!, Passes.Specialize, "Microsoft-Windows-Deployment", "amd64"));
        Assert.Contains("schneegans.de", UnattendWriter.ToText(result.Document!), StringComparison.Ordinal);
    }

    [Fact]
    public void Compile_RandomComputerName_WritesAsterisk()
    {
        var result = Compiler.Compile(UnattendDocument.CreateEmpty(),
            new WinForgeProject { ComputerName = new(ComputerNameMode.Random, null) });

        Assert.Equal("*", Value(Component(result.Document!, Passes.Specialize, Components.ShellSetup), "ComputerName"));
    }

    [Fact]
    public void Compile_PredefinedAccount_WritesHiddenPasswordNeverPlainText()
    {
        const string password = "S3nh@<&>Forte";
        var project = new WinForgeProject
        {
            Accounts = new AccountsSettings(AccountCreationMode.Predefined,
                [new LocalAccountDefinition("tecnico", "Técnico TI", LocalAccountGroup.Administrators, RequirePasswordChangeAtFirstLogon: true)]),
        };
        var secrets = new UnattendSecrets(new Dictionary<string, string> { ["tecnico"] = password });

        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), project, secrets);

        Assert.True(result.Succeeded);
        var text = UnattendWriter.ToText(result.Document!);
        Assert.DoesNotContain(password, text, StringComparison.Ordinal);
        Assert.DoesNotContain("S3nh@", text, StringComparison.Ordinal);

        var account = Component(result.Document!, Passes.OobeSystem, Components.ShellSetup)
            .Element(U("UserAccounts"))!.Element(U("LocalAccounts"))!.Element(U("LocalAccount"))!;
        Assert.Equal("add", (string?)account.Attribute(Wcm + "action"));
        Assert.Equal("false", Value(account, "Password", "PlainText"));
        Assert.True(UnattendPasswordEncoder.TryDecode(Value(account, "Password", "Value")!, UnattendPasswordKind.Password, out var decoded));
        Assert.Equal(password, decoded);
        Assert.Equal("Administrators", Value(account, "Group"));
        Assert.Equal("tecnico", Value(account, "Name"));
        Assert.Contains("xmlns:wcm=", text, StringComparison.Ordinal);
        Assert.DoesNotContain("p1:", text, StringComparison.Ordinal);
        Assert.Contains(result.Report.Issues, i => i.Code == "accounts.passwordChange.pending");
    }

    [Fact]
    public void Compile_PredefinedAccountWithoutPassword_CriaComSenhaEmBranco()
    {
        var project = new WinForgeProject
        {
            Accounts = new AccountsSettings(AccountCreationMode.Predefined,
                [new LocalAccountDefinition("tecnico", Group: LocalAccountGroup.Administrators, RequirePasswordChangeAtFirstLogon: true)]),
        };

        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), project);

        Assert.True(result.Succeeded);
        var account = Component(result.Document!, Passes.OobeSystem, Components.ShellSetup)
            .Element(U("UserAccounts"))!.Element(U("LocalAccounts"))!.Element(U("LocalAccount"))!;
        Assert.True(UnattendPasswordEncoder.TryDecode(Value(account, "Password", "Value")!, UnattendPasswordKind.Password, out var decoded));
        Assert.Equal(string.Empty, decoded);
        Assert.DoesNotContain(result.Report.Issues, i => i.Code == "accounts.passwordChange.pending");
    }

    [Fact]
    public void Compile_InvalidProject_ReturnsErrorsWithoutDocument()
    {
        var result = Compiler.Compile(UnattendDocument.CreateEmpty(),
            new WinForgeProject { ComputerName = new(ComputerNameMode.Manual, "123") });

        Assert.False(result.Succeeded);
        Assert.Contains(result.Report.Issues, i => i.Code == "computer.name.numeric");
    }

    [Fact]
    public void Compile_TwiceOnSameOutput_IsIdempotent()
    {
        var project = new WinForgeProject { Locale = PtBr, ComputerName = new(ComputerNameMode.Manual, "PC-01") };

        var first = Compiler.Compile(UnattendDocument.CreateEmpty(), project);
        var second = Compiler.Compile(first.Document!, project);

        Assert.True(XNode.DeepEquals(first.Document!.Xml.Root, second.Document!.Xml.Root));
    }

    [Fact]
    public void UnattendSecrets_ToString_IsRedacted()
    {
        var secrets = new UnattendSecrets(new Dictionary<string, string> { ["a"] = "Xq9!pw" });

        Assert.DoesNotContain("Xq9!pw", secrets.ToString(), StringComparison.Ordinal);
    }
}
