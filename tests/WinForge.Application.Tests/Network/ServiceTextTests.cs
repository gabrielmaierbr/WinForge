using WinForge.Application.Network;

namespace WinForge.Application.Tests.Network;

public class ServiceTextTests
{
    [Theory]
    [InlineData("    TIPO                       : 30  WIN32\n    ESTADO                     : 4  RUNNING\n", true)]
    [InlineData("        TYPE               : 30  WIN32\n        STATE              : 1  STOPPED\n", false)]
    [InlineData("        STATE              : 4  RUNNING\n", true)]
    [InlineData("", false)]
    public void IsRunning_ScQueryOutput_ReadsStateInAnyLanguage(string output, bool expected)
    {
        Assert.Equal(expected, ServiceText.IsRunning(output));
    }
}
