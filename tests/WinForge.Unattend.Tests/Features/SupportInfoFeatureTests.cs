using WinForge.Core.Personalization;
using WinForge.Core.Project;
using WinForge.Unattend.Features;
using WinForge.Unattend.Features.Handlers;
using WinForge.Unattend.Xml;

namespace WinForge.Unattend.Tests.Features;

public class SupportInfoFeatureTests
{
    private static readonly FeatureCompiler Compiler = FeatureCompiler.CreateDefault();

    [Fact]
    public void Compile_Desligado_NadaGerado()
    {
        var project = new WinForgeProject { Support = new SupportInfoSettings { Apply = false, Manufacturer = "Loja" } };

        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), project);

        Assert.Empty(result.MediaFiles);
        Assert.DoesNotContain(result.Assets, static a => a.RelativePath == SupportInfoFeatureHandler.Script);
    }

    [Fact]
    public void Compile_Dados_ScriptGravaRegistro()
    {
        var project = new WinForgeProject
        {
            Support = new SupportInfoSettings
            {
                Apply = true,
                Manufacturer = "Info D'Ávila",
                Phone = "(11) 4000-0000",
                Hours = "Seg a Sex, 8h às 18h",
                Url = "infodavila.com.br",
            },
        };

        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), project);

        Assert.True(result.Succeeded);
        Assert.Empty(result.MediaFiles);
        var script = Assert.Single(result.Assets, static a => a.RelativePath == SupportInfoFeatureHandler.Script).Content;
        Assert.Contains("Manufacturer = 'Info D''Ávila'", script, StringComparison.Ordinal);
        Assert.Contains("SupportURL = 'https://infodavila.com.br/'", script, StringComparison.Ordinal);
        Assert.DoesNotContain("Logo", script, StringComparison.Ordinal);
        Assert.Contains("OEMInformation", script, StringComparison.Ordinal);
        Assert.Contains(SupportInfoFeatureHandler.CommandDescription, result.Document!.Xml.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Compile_SiteInvalido_ErroSemScript()
    {
        var project = new WinForgeProject { Support = new SupportInfoSettings { Apply = true, Manufacturer = "Loja", Url = "javascript:alert(1)" } };

        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), project);

        Assert.False(result.Succeeded);
        Assert.DoesNotContain(result.Assets, static a => a.RelativePath == SupportInfoFeatureHandler.Script);
    }
}
