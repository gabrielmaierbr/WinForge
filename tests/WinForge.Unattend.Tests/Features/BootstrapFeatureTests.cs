using WinForge.Core.Drivers;
using WinForge.Core.Project;
using WinForge.Unattend.Features;
using WinForge.Unattend.Features.Handlers;
using WinForge.Unattend.Xml;

namespace WinForge.Unattend.Tests.Features;

public class BootstrapFeatureTests
{
    private static readonly FeatureCompiler Compiler = FeatureCompiler.CreateDefault();

    [Fact]
    public void Compile_SemAppsESemDrivers_SemBootstrap()
    {
        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), new WinForgeProject());
        Assert.DoesNotContain(result.Assets, static a => a.RelativePath == BootstrapFeatureHandler.Script);
    }

    [Fact]
    public void Compile_SoBackupDeDrivers_RegistraBootstrap()
    {
        var project = new WinForgeProject { Drivers = new DriversSettings(@"E:\Drivers-PC") };

        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), project);

        Assert.True(project.NeedsSetupCenter);
        Assert.Contains(result.Assets, static a => a.RelativePath == BootstrapFeatureHandler.Script);
    }
}
