using WinForge.Core.Layout;

namespace WinForge.Core.Tests.Layout;

public class WindowFitTests
{
    [Fact]
    public void Fit_1080pAt125Percent_StaysInsideWorkArea()
    {
        // 1920×1080 a 125% = 1536×864 DIP; barra de tarefas de 48 → área útil 1536×816.
        var b = WindowFit.Fit(1200, 760, 900, 580, 0, 0, 1536, 816);
        Assert.Equal(1200, b.Width);
        Assert.Equal(760, b.Height);
        Assert.True(b.Top >= 0 && b.Top + b.Height <= 816);
        Assert.True(b.Left >= 0 && b.Left + b.Width <= 1536);
    }

    [Fact]
    public void Fit_SmallerThanWindow_ShrinksWithMargin()
    {
        var b = WindowFit.Fit(1320, 840, 900, 580, 0, 0, 1366, 720);
        Assert.Equal(1366 - 2 * WindowFit.Margin, b.Width);
        Assert.Equal(720 - 2 * WindowFit.Margin, b.Height);
        Assert.Equal(WindowFit.Margin, b.Top);
    }

    [Fact]
    public void Fit_AreaSmallerThanMinimum_IgnoresMinimum()
    {
        var b = WindowFit.Fit(1200, 760, 900, 580, 0, 0, 800, 560);
        Assert.Equal(800 - 2 * WindowFit.Margin, b.Width);
        Assert.Equal(560 - 2 * WindowFit.Margin, b.Height);
    }

    [Fact]
    public void Fit_WorkAreaWithOffset_CentersInsideIt()
    {
        // Barra de tarefas à esquerda: área útil começa em x = 60.
        var b = WindowFit.Fit(1000, 600, 700, 500, 60, 0, 1476, 864);
        Assert.Equal(60 + (1476 - 1000) / 2d, b.Left);
        Assert.Equal((864 - 600) / 2d, b.Top);
    }
}
