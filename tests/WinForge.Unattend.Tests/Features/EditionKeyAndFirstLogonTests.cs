using WinForge.Core.Features;
using WinForge.Core.Personalization;
using WinForge.Core.Project;
using WinForge.Core.Security;
using WinForge.Unattend.Features;
using WinForge.Unattend.Features.Handlers;
using WinForge.Unattend.Personalization;
using WinForge.Unattend.Security;
using WinForge.Unattend.Xml;

namespace WinForge.Unattend.Tests.Features;

public class EditionKeyAndFirstLogonTests
{
    private static readonly FeatureCompiler Compiler = FeatureCompiler.CreateDefault();

    private static WinForgeProject Edition(string editionId) => new()
    {
        Target = new WindowsTarget(TargetArchitecture.Amd64, 26100, editionId),
        SourceIso = new SourceIsoSettings(@"C:\iso\win11.iso", 1, "Windows 11 Home"),
    };

    [Fact]
    public void Compile_EdicaoHome_GravaChaveGenericaSemAtivar()
    {
        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), Edition("Core"));

        Assert.True(result.Succeeded);
        var xml = result.Document!.Xml.ToString();
        Assert.Contains("<Key>YTMG3-N6DKC-DKB77-7M9GH-8HVX7</Key>", xml, StringComparison.Ordinal);
        Assert.Contains("<WillShowUI>OnError</WillShowUI>", xml, StringComparison.Ordinal);
        Assert.Contains("<Value>1</Value>", xml, StringComparison.Ordinal);
        Assert.DoesNotContain(result.Report.Issues, static i => i.Code == "edition.productKeyInMedia");
    }

    [Fact]
    public void Compile_ChaveDoUsuario_SubstituiGenericaEAtivaNoSpecialize()
    {
        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), Edition("Professional"),
            new UnattendSecrets(productKey: "abcde-fghij-klmno-pqrst-uvwxy"));

        Assert.True(result.Succeeded);
        var xml = result.Document!.Xml.ToString();
        Assert.DoesNotContain("VK7JG-NPHTM-C97JM-9MPGT-3V66T", xml, StringComparison.Ordinal);
        Assert.Contains("<Key>ABCDE-FGHIJ-KLMNO-PQRST-UVWXY</Key>", xml, StringComparison.Ordinal);
        Assert.Contains("<ProductKey>ABCDE-FGHIJ-KLMNO-PQRST-UVWXY</ProductKey>", xml, StringComparison.Ordinal);
        Assert.Contains(result.Report.Issues, static i => i.Code == "edition.productKeyInMedia");
    }

    [Fact]
    public void Compile_ChaveInvalida_Erro()
    {
        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), Edition("Professional"), new UnattendSecrets(productKey: "123"));

        Assert.False(result.Succeeded);
        Assert.Contains(result.Report.Issues, static i => i.Code == "edition.productKey.invalid");
    }

    [Fact]
    public void Compile_SemEdicaoNemChave_NaoGravaProductKey()
    {
        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), new WinForgeProject());

        Assert.DoesNotContain("ProductKey", result.Document!.Xml.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Compile_Regiao_SetWinHomeLocationNoPrimeiroLogon()
    {
        var project = new WinForgeProject
        {
            Locale = new LocaleSettings(ChoiceMode.Custom, "pt-BR", ["0416:00010416"], "pt-BR", "pt-BR", "32"),
        };

        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), project);

        Assert.True(result.Succeeded);
        var script = result.Assets.Single(static a => a.RelativePath == UserFirstLogonFeatureHandler.Script).Content;
        Assert.Contains("Set-WinHomeLocation -GeoId 32", script, StringComparison.Ordinal);
        Assert.Contains("WinForgeFirstLogon", script, StringComparison.Ordinal);
        Assert.Contains(UserFirstLogonFeatureHandler.CommandDescription, result.Document!.Xml.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void BuildScript_NadaEscolhido_Nulo()
    {
        Assert.Null(UserFirstLogonFeatureHandler.BuildScript(null, PersonalizationSettings.None));
    }

    [Fact]
    public void BuildScript_MelhorDesempenho_DesligaTodosOsEfeitos()
    {
        var script = UserFirstLogonFeatureHandler.BuildScript(null, new PersonalizationSettings { VisualEffects = VisualEffectsMode.BestPerformance })!;

        Assert.Contains("VisualFXSetting -Value 2", script, StringComparison.Ordinal);
        Assert.Equal(VisualEffectCatalog.Effects.Count, script.Split("-Name 'DefaultValue' -Value 0").Length - 1);
        Assert.Contains(@"VisualEffects\DragFullWindows' -Name 'DefaultValue' -Value 0", script, StringComparison.Ordinal);
    }

    [Fact]
    public void BuildScript_Personalizado_SoMarcadosLigados()
    {
        var s = new PersonalizationSettings
        {
            VisualEffects = VisualEffectsMode.Custom,
            CustomVisualEffects = VisualEffect.FontSmoothing | VisualEffect.ThumbnailsOrIcon,
        };

        var script = UserFirstLogonFeatureHandler.BuildScript(null, s)!;

        Assert.Contains("VisualFXSetting -Value 3", script, StringComparison.Ordinal);
        Assert.Contains(@"VisualEffects\FontSmoothing' -Name 'DefaultValue' -Value 1", script, StringComparison.Ordinal);
        Assert.Contains(@"VisualEffects\ThumbnailsOrIcon' -Name 'DefaultValue' -Value 1", script, StringComparison.Ordinal);
        Assert.Contains(@"VisualEffects\DropShadow' -Name 'DefaultValue' -Value 0", script, StringComparison.Ordinal);
    }

    [Fact]
    public void BuildScript_PastasDoIniciar_GravaVisiblePlaces()
    {
        var s = new PersonalizationSettings { CustomStartFolders = true, StartFolders = StartFolder.Settings | StartFolder.Documents };

        var script = UserFirstLogonFeatureHandler.BuildScript(null, s)!;

        Assert.Contains("VisiblePlaces", script, StringComparison.Ordinal);
        Assert.Contains(VisualEffectCatalog.VisiblePlaces(s.StartFolders), script, StringComparison.Ordinal);
        Assert.DoesNotContain("VisualFXSetting", script, StringComparison.Ordinal);
    }

    [Fact]
    public void Plan_Jogos_ValoresDoWinhance()
    {
        var edits = SecurityPlanner.Plan(new SecuritySettings
        {
            GamingSystemResponsiveness = true,
            GamingCpuPriority = true,
            GamingHighScheduling = true,
        }).Edits;

        Assert.Contains(edits, static e => e.Name == "SystemResponsiveness" && e.Value == "10");
        Assert.Contains(edits, static e => e.Name == "Priority" && e.Value == "6" && e.Key.EndsWith(@"Tasks\Games", StringComparison.Ordinal));
        Assert.Contains(edits, static e => e.Name == "Scheduling Category" && e.Value == "High" && e.Kind == RegistryValueKind.Text);
    }

    [Theory]
    [InlineData("windows", "AllowRecallEnablement")]
    [InlineData("windows", "DisableClickToDo")]
    [InlineData("windows", "TurnOffWindowsCopilot")]
    [InlineData("windows", "DisableAIFeatures")]
    [InlineData("edge", "HubsSidebarEnabled")]
    [InlineData("edge", "ComposeInlineEnabled")]
    [InlineData("office", "EnableCopilot")]
    [InlineData("office", "optionalconnectedexperiencesenabled")]
    public void Plan_IA_CadaGrupoGravaSuasPoliticas(string group, string valueName)
    {
        var settings = group switch
        {
            "windows" => new SecuritySettings { DisableWindowsAi = true },
            "edge" => new SecuritySettings { DisableEdgeAi = true },
            _ => new SecuritySettings { DisableOfficeAi = true },
        };

        var edits = SecurityPlanner.Plan(settings).Edits;

        Assert.Contains(edits, e => e.Name == valueName);
        Assert.All(edits, e => Assert.Equal("ai." + group, e.SettingId));
    }
}
