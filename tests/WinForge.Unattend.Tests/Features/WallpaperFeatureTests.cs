using WinForge.Core.Personalization;
using WinForge.Core.Project;
using WinForge.Unattend.Features;
using WinForge.Unattend.Features.Handlers;
using WinForge.Unattend.Xml;

namespace WinForge.Unattend.Tests.Features;

public class WallpaperFeatureTests
{
    private static readonly FeatureCompiler Compiler = FeatureCompiler.CreateDefault();

    [Fact]
    public void Compile_SemPapelDeParede_NadaNaMidia()
    {
        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), new WinForgeProject());

        Assert.Empty(result.MediaFiles);
        Assert.DoesNotContain(result.Assets, static a => a.RelativePath == WallpaperFeatureHandler.Script);
    }

    [Fact]
    public void Compile_DesktopEBloqueio_CopiaImagensEGeraScript()
    {
        var project = new WinForgeProject
        {
            Personalization = new PersonalizationSettings
            {
                DesktopWallpaper = @"D:\Imagens\Praia.JPG",
                WallpaperFit = WallpaperFit.Fit,
                LockScreenWallpaper = @"D:\Imagens\logo.png",
            },
        };

        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), project);

        Assert.True(result.Succeeded);
        Assert.Equal([@"Assets\Wallpapers\desktop.jpg", @"Assets\Wallpapers\lockscreen.png"], result.MediaFiles.Select(static f => f.RelativePath));
        var script = Assert.Single(result.Assets, static a => a.RelativePath == WallpaperFeatureHandler.Script).Content;
        Assert.Contains("$desktopFile = 'desktop.jpg'", script, StringComparison.Ordinal);
        Assert.Contains("$style = '6'", script, StringComparison.Ordinal);
        Assert.Contains("PersonalizationCSP", script, StringComparison.Ordinal);
        Assert.Contains(WallpaperFeatureHandler.CommandDescription, result.Document!.Xml.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Validate_FormatoNaoSuportado_Erro()
    {
        var project = new WinForgeProject { Personalization = new PersonalizationSettings { DesktopWallpaper = @"D:\x.gif" } };

        var report = ProjectValidator.Validate(project);

        Assert.Contains(report.Issues, static i => i.Code == "personalization.wallpaper.format");
    }

    [Theory]
    [InlineData(WallpaperFit.Fill, "10")]
    [InlineData(WallpaperFit.Fit, "6")]
    [InlineData(WallpaperFit.Span, "22")]
    public void Registry_Ajustes_ValoresDoWindows(WallpaperFit fit, string style) =>
        Assert.Equal(style, WallpaperFiles.Registry(fit).Style);
}
