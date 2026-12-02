using WinForge.Core.Images;
using WinForge.Deployment.Iso;

namespace WinForge.Deployment.Tests.Iso;

public sealed class MediaLayoutInspectorTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "WinForgeTests", Guid.NewGuid().ToString("N"));

    private void Touch(string relative)
    {
        var path = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, [0]);
    }

    private void CreateStandardMedia(string installName = "install.wim")
    {
        Touch("setup.exe");
        Touch(Path.Combine("sources", "boot.wim"));
        Touch(Path.Combine("sources", installName));
        Touch(Path.Combine("boot", "etfsboot.com"));
        Touch(Path.Combine("efi", "microsoft", "boot", "efisys.bin"));
    }

    private static IEnumerable<string> Codes(MediaLayout l) => l.Issues.Select(static i => i.Code);

    [Fact]
    public void Inspect_StandardMedia_IsUsableWithBiosAndUefi()
    {
        CreateStandardMedia();

        var layout = MediaLayoutInspector.Inspect(_root);

        Assert.True(layout.IsUsable);
        Assert.Empty(layout.Issues);
        Assert.Equal(InstallImageKind.Wim, layout.InstallImageKind);
        Assert.True(layout.SupportsBios);
        Assert.True(layout.SupportsUefi);
        Assert.False(layout.ExceedsFat32Limit);
    }

    [Fact]
    public void Inspect_EsdMedia_DetectsEsd()
    {
        CreateStandardMedia("install.esd");

        Assert.Equal(InstallImageKind.Esd, MediaLayoutInspector.Inspect(_root).InstallImageKind);
    }

    [Fact]
    public void Inspect_SplitWim_IsNotUsable()
    {
        CreateStandardMedia("install.swm");

        var layout = MediaLayoutInspector.Inspect(_root);

        Assert.False(layout.IsUsable);
        Assert.Contains("media.splitWimUnsupported", Codes(layout));
    }

    [Fact]
    public void Inspect_EmptyFolder_ReportsAllMissing()
    {
        Directory.CreateDirectory(_root);

        var codes = Codes(MediaLayoutInspector.Inspect(_root)).ToList();

        Assert.Contains("media.setupMissing", codes);
        Assert.Contains("media.bootWimMissing", codes);
        Assert.Contains("media.installImageMissing", codes);
        Assert.Contains("media.noBootImage", codes);
    }

    [Fact]
    public void Inspect_ExistingAnswerFileAndPayload_WarnsButStaysUsable()
    {
        CreateStandardMedia();
        Touch("autounattend.xml");
        Directory.CreateDirectory(Path.Combine(_root, "sources", "$OEM$", "$1", "WinForgeDeployment"));

        var layout = MediaLayoutInspector.Inspect(_root);

        Assert.True(layout.IsUsable);
        Assert.True(layout.HasAnswerFile);
        Assert.True(layout.HasWinForgePayload);
        Assert.Contains("media.answerFileExists", Codes(layout));
        Assert.Contains("media.winForgePayloadExists", Codes(layout));
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }
}
