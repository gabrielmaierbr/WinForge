using WinForge.Core.Project;
using WinForge.Core.Security;
using WinForge.Unattend.Features;
using WinForge.Unattend.Personalization;
using WinForge.Unattend.Xml;

namespace WinForge.Unattend.Tests.Features;

public sealed class OobeTests
{
    private static readonly FeatureCompiler Compiler = FeatureCompiler.CreateDefault();

    private static string Xml(SecuritySettings security)
    {
        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), new WinForgeProject { Security = security });
        Assert.True(result.Succeeded);
        return result.Document!.Xml.ToString();
    }

    [Fact]
    public void Compile_Padrao_AceitaEulaSemResponderPrivacidade()
    {
        var xml = Xml(SecuritySettings.None);

        Assert.Contains("<AcceptEula>true</AcceptEula>", xml, StringComparison.Ordinal);
        Assert.Contains("<HideEULAPage>true</HideEULAPage>", xml, StringComparison.Ordinal);
        Assert.DoesNotContain("ProtectYourPC", xml, StringComparison.Ordinal);
        Assert.DoesNotContain(SetupUpdatesBlock.CleanupDescription, xml, StringComparison.Ordinal);
    }

    [Fact]
    public void Compile_PularPerguntas_ProtectYourPcTres()
    {
        Assert.Contains("<ProtectYourPC>3</ProtectYourPC>", Xml(new SecuritySettings { SkipPrivacyQuestions = true }), StringComparison.Ordinal);
    }

    [Fact]
    public void Compile_PularAtualizacoes_PrimeiroLogonRestauraWindowsUpdate()
    {
        var xml = Xml(new SecuritySettings { SkipSetupUpdates = true });

        Assert.Contains(SetupUpdatesBlock.CleanupDescription, xml, StringComparison.Ordinal);
        Assert.Contains("Remove-ItemProperty", xml, StringComparison.Ordinal);
        Assert.Contains("UseWUServer", xml, StringComparison.Ordinal);
    }

    [Fact]
    public void Compile_DuasVezes_UmComandoDePrimeiroLogon()
    {
        var project = new WinForgeProject { Security = new SecuritySettings { SkipSetupUpdates = true } };
        var first = Compiler.Compile(UnattendDocument.CreateEmpty(), project);
        var second = Compiler.Compile(first.Document!, project);

        var xml = second.Document!.Xml.ToString();
        Assert.Equal(1, xml.Split(SetupUpdatesBlock.CleanupDescription).Length - 1);
    }

    [Theory]
    [InlineData(UacLevel.AlwaysNotify, "2", "1")]
    [InlineData(UacLevel.Default, "5", "1")]
    [InlineData(UacLevel.NoDimming, "5", "0")]
    [InlineData(UacLevel.NeverNotify, "0", "0")]
    public void Plan_NivelDoUac_ValoresDoControleDeslizante(UacLevel level, string consent, string secure)
    {
        var edits = SecurityPlanner.Plan(new SecuritySettings { Uac = level }).Edits;

        Assert.Contains(edits, static e => e is { Name: "EnableLUA", Value: "1" });
        Assert.Contains(edits, e => e.Name == "ConsentPromptBehaviorAdmin" && e.Value == consent);
        Assert.Contains(edits, e => e.Name == "PromptOnSecureDesktop" && e.Value == secure);
    }

    [Fact]
    public void Plan_UacPadrao_NadaGravado()
    {
        Assert.DoesNotContain(SecurityPlanner.Plan(SecuritySettings.None).Edits, static e => e.SettingId == "security.uac");
    }

    [Fact]
    public void WeakeningChoices_NuncaNotificar_Destacado()
    {
        Assert.Contains(new SecuritySettings { Uac = UacLevel.NeverNotify }.WeakeningChoices(), static c => c.Contains("UAC", StringComparison.Ordinal));
        Assert.DoesNotContain(new SecuritySettings { Uac = UacLevel.Default }.WeakeningChoices(), static c => c.Contains("UAC", StringComparison.Ordinal));
    }

    [Fact]
    public void Plan_PrivacidadeDaInstalacao_DesligaSegundaRodadaELocalizarDispositivo()
    {
        var edits = SecurityPlanner.Plan(new SecuritySettings { SkipPrivacyQuestions = true, DisableFindMyDevice = true }).Edits;

        Assert.Contains(edits, static e => e is { Name: "DisablePrivacyExperience", Value: "1", Hive: RegistryHive.Machine });
        Assert.Contains(edits, static e => e is { Name: "AllowFindMyDevice", Value: "0" });
    }

    [Fact]
    public void Plan_PularAtualizacoes_ApontaParaServidorLocal()
    {
        var edits = SecurityPlanner.Plan(new SecuritySettings { SkipSetupUpdates = true }).Edits;

        foreach (var name in SetupUpdatesBlock.ServerValues)
        {
            Assert.Contains(edits, e => e.Name == name && e.Value == SetupUpdatesBlock.LocalServer);
        }

        Assert.Contains(edits, static e => e is { Name: "UseWUServer", Value: "1" });
    }
}
