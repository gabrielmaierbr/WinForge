using WinForge.Core.Personalization;
using WinForge.Core.Project;
using WinForge.Unattend.Features;
using WinForge.Unattend.Features.Handlers;
using WinForge.Unattend.Personalization;
using WinForge.Unattend.Xml;

namespace WinForge.Unattend.Tests.Features;

public class ColorThemeTests
{
    private static readonly FeatureCompiler Compiler = FeatureCompiler.CreateDefault();

    private static WinForgeProject With(PersonalizationSettings p) => new() { Personalization = p };

    [Fact]
    public void Plan_TemaEscuro_GravaPersonalizeNoPrimeiroLogon()
    {
        var edits = PersonalizationPlanner.Plan(new PersonalizationSettings { ColorTheme = ColorTheme.Dark, AccentOnTitleBars = true });

        Assert.Contains(edits, static e => e.Name == "SystemUsesLightTheme" && e.Value == "0" && e.Hive == RegistryHive.CurrentUser);
        Assert.Contains(edits, static e => e.Name == "AppsUseLightTheme" && e.Value == "0");
        Assert.Contains(edits, static e => e.Key == @"Software\Microsoft\Windows\DWM" && e.Name == "ColorPrevalence" && e.Value == "1");
    }

    [Fact]
    public void Plan_Preserve_NaoGeraCores()
    {
        Assert.DoesNotContain(PersonalizationPlanner.Plan(PersonalizationSettings.None), static e => e.SettingId.StartsWith("colors.", StringComparison.Ordinal));
    }

    [Fact]
    public void RgbaDword_BytesNaOrdemRgba()
    {
        // #0078D4 → bytes 00 78 D4 FF → 0xFFD47800 (como inteiro com sinal).
        Assert.Equal(unchecked((int)0xFFD47800), ColorThemeFeatureHandler.RgbaDword("#0078D4"));
    }

    [Fact]
    public void Compile_DestaqueECorSolida_GeraScriptDePrimeiroLogon()
    {
        var result = Compiler.Compile(UnattendDocument.CreateEmpty(),
            With(new PersonalizationSettings { AccentColor = "#0078D4", WallpaperColor = "#102030" }));

        Assert.True(result.Succeeded);
        Assert.Contains(ColorThemeFeatureHandler.CommandDescription, result.Document!.Xml.ToString(), StringComparison.Ordinal);
        var script = result.Assets.Single(static a => a.RelativePath == ColorThemeFeatureHandler.Script).Content;
        Assert.Contains("AccentPalette", script, StringComparison.Ordinal);
        Assert.Contains("$rgbText = '16 32 48'", script, StringComparison.Ordinal);
        Assert.Contains("RunOnce", script, StringComparison.Ordinal);
    }

    [Fact]
    public void Compile_SemCores_SemComando()
    {
        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), With(PersonalizationSettings.None));

        Assert.DoesNotContain(ColorThemeFeatureHandler.CommandDescription, result.Document!.Xml.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Validate_ImagemECorSolida_Erro()
    {
        var report = ProjectValidator.Validate(With(new PersonalizationSettings { DesktopWallpaper = @"C:\a.jpg", WallpaperColor = "#000000" }));

        Assert.Contains(report.Issues, static i => i.Code == "personalization.wallpaper.both");
    }

    [Theory]
    [InlineData("0078d4", "#0078D4")]
    [InlineData("#ABCDEF", "#ABCDEF")]
    [InlineData("#12345", null)]
    [InlineData("azul", null)]
    public void HexColor_Normalize(string input, string? expected)
    {
        Assert.Equal(expected, HexColor.Normalize(input));
    }
}
