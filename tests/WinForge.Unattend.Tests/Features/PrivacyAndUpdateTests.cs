using WinForge.Core.Personalization;
using WinForge.Core.Security;
using WinForge.Unattend.Personalization;

namespace WinForge.Unattend.Tests.Features;

public class PrivacyAndUpdateTests
{
    [Theory]
    [InlineData("privacy.diagnosticData", "AllowTelemetry", "0")]
    [InlineData("privacy.inking", "Enabled", "0")]
    [InlineData("privacy.tailored", "TailoredExperiencesWithDiagnosticDataEnabled", "0")]
    [InlineData("privacy.feedback", "NumberOfSIUFInPeriod", "0")]
    [InlineData("privacy.oneDriveBackup", "KFMBlockOptIn", "1")]
    public void Plan_Privacidade_GravaValor(string id, string name, string value)
    {
        var edits = SecurityPlanner.Plan(new SecuritySettings
        {
            DisableDiagnosticData = true,
            DisableInkingTypingImprovement = true,
            DisableTailoredExperiences = true,
            DisableFeedbackRequests = true,
            BlockOneDriveBackup = true,
        }).Edits;

        Assert.Contains(edits, e => e.SettingId == id && e.Name == name && e.Value == value);
    }

    [Fact]
    public void Plan_PadraoDoWindowsUpdate_NadaGravado()
    {
        Assert.DoesNotContain(SecurityPlanner.Plan(SecuritySettings.None).Edits, static e => e.SettingId.StartsWith("update.", StringComparison.Ordinal));
    }

    [Fact]
    public void Plan_SomenteSeguranca_AdiaRecursosSemDesativar()
    {
        var edits = SecurityPlanner.Plan(new SecuritySettings { UpdatePolicy = UpdatePolicy.SecurityOnly, UpdatesAsSoonAsAvailable = true }).Edits;

        Assert.Contains(edits, static e => e.Name == "DeferFeatureUpdatesPeriodInDays" && e.Value == "365");
        Assert.DoesNotContain(edits, static e => e.Name == "IsContinuousInnovationOptedIn");
        AssertNeverDisables(edits);
    }

    [Fact]
    public void Plan_ApenasAvisar_AUOptions2MesmoImpedindoReinicio()
    {
        var edits = SecurityPlanner.Plan(new SecuritySettings { UpdatePolicy = UpdatePolicy.NotifyOnly, PreventUpdateAutoRestart = true }).Edits;

        Assert.Equal("2", Assert.Single(edits, static e => e.Name == "AUOptions").Value);
        Assert.Contains(edits, static e => e.Name == "NoAutoRebootWithLoggedOnUsers" && e.Value == "1");
        AssertNeverDisables(edits);
    }

    [Fact]
    public void Plan_ImpedirReinicioERecebersCedo_AUOptions4EContinuousInnovation()
    {
        var edits = SecurityPlanner.Plan(new SecuritySettings { PreventUpdateAutoRestart = true, UpdatesAsSoonAsAvailable = true }).Edits;

        Assert.Equal("4", Assert.Single(edits, static e => e.Name == "AUOptions").Value);
        Assert.Contains(edits, static e => e.Name == "IsContinuousInnovationOptedIn" && e.Value == "1");
        AssertNeverDisables(edits);
    }

    [Theory]
    [InlineData(DeliveryOptimizationMode.LocalNetwork, "1")]
    [InlineData(DeliveryOptimizationMode.LocalAndInternet, "3")]
    [InlineData(DeliveryOptimizationMode.Disabled, "0")]
    public void Plan_OtimizacaoDeEntrega_DODownloadMode(DeliveryOptimizationMode mode, string value)
    {
        var edit = Assert.Single(SecurityPlanner.Plan(new SecuritySettings { DeliveryOptimization = mode }).Edits);

        Assert.Equal("DODownloadMode", edit.Name);
        Assert.Equal(value, edit.Value);
    }

    [Fact]
    public void Plan_OcultarRecomendados_PoliticaEAmbienteEducacional()
    {
        var edits = PersonalizationPlanner.Plan(new PersonalizationSettings { HideStartRecommended = true });

        Assert.Equal(3, edits.Count);
        Assert.All(edits, static e => Assert.Equal("1", e.Value));
        Assert.Contains(edits, static e => e.Name == "IsEducationEnvironment");
    }

    private static void AssertNeverDisables(IEnumerable<RegistryEdit> edits) =>
        Assert.DoesNotContain(edits, static e => (e.Name == "NoAutoUpdate" && e.Value == "1") || e.Name == "DisableWindowsUpdateAccess" || (e.Name == "AUOptions" && e.Value == "1"));
}
