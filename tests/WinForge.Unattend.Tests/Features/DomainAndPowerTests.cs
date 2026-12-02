using WinForge.Core.Project;
using WinForge.Core.Security;
using WinForge.Unattend.Features;
using WinForge.Unattend.Features.Handlers;
using WinForge.Unattend.Security;
using WinForge.Unattend.Xml;

namespace WinForge.Unattend.Tests.Features;

public class DomainAndPowerTests
{
    private static readonly FeatureCompiler Compiler = FeatureCompiler.CreateDefault();

    private static WinForgeProject Join(string account = "tecnico") => new()
    {
        Target = new WindowsTarget(TargetArchitecture.Amd64, 26300, "Professional"),
        DomainJoin = new DomainJoinSettings(DomainJoinMode.Now, "empresa.local", account),
    };

    [Fact]
    public void Compile_IngressoAgora_GeraUnattendedJoinComAviso()
    {
        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), Join(), new UnattendSecrets(null, "S3nha!"));

        Assert.True(result.Succeeded);
        var xml = result.Document!.Xml.ToString();
        Assert.Contains("Microsoft-Windows-UnattendedJoin", xml, StringComparison.Ordinal);
        Assert.Contains("<JoinDomain>empresa.local</JoinDomain>", xml, StringComparison.Ordinal);
        Assert.Contains("<Username>tecnico</Username>", xml, StringComparison.Ordinal);
        Assert.Contains(result.Report.Issues, static i => i.Code == "domain.passwordInMedia");
    }

    [Fact]
    public void Compile_IngressoSemSenha_Erro()
    {
        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), Join());

        Assert.False(result.Succeeded);
        Assert.Contains(result.Report.Issues, static i => i.Code == "domain.password.missing");
    }

    [Fact]
    public void Compile_ConfigurarDepois_SemUnattendedJoin()
    {
        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), new WinForgeProject());
        Assert.DoesNotContain("UnattendedJoin", result.Document!.Xml.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Validate_IngressoNoHome_Erro()
    {
        var project = Join() with { Target = new WindowsTarget(TargetArchitecture.Amd64, 26300, "Core") };
        Assert.Contains(ProjectValidator.Validate(project).Issues, static i => i.Code == "domain.home");
    }

    [Theory]
    [InlineData(@"EMPRESA\joao", "EMPRESA", "joao")]
    [InlineData("joao@empresa.local", "empresa.local", "joao")]
    [InlineData("joao", "empresa.local", "joao")]
    public void SplitAccount_Formatos(string account, string domain, string user) =>
        Assert.Equal((domain, user), DomainJoinFeatureHandler.SplitAccount(account, "empresa.local"));

    [Fact]
    public void Compile_PlanoAltoDesempenho_ComandoPowercfg()
    {
        var project = new WinForgeProject { Security = new SecuritySettings { PowerPlan = PowerPlan.HighPerformance } };

        var xml = Compiler.Compile(UnattendDocument.CreateEmpty(), project).Document!.Xml.ToString();

        Assert.Contains(PowerPlanFeatureHandler.CommandDescription, xml, StringComparison.Ordinal);
        Assert.Contains("powercfg.exe /setactive 8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c", xml, StringComparison.Ordinal);
    }

    [Fact]
    public void Compile_PlanoNaoAlterar_SemComando() =>
        Assert.DoesNotContain(PowerPlanFeatureHandler.CommandDescription,
            Compiler.Compile(UnattendDocument.CreateEmpty(), new WinForgeProject()).Document!.Xml.ToString(), StringComparison.Ordinal);
}
