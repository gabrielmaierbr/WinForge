using WinForge.Core.Features;

namespace WinForge.Core.Tests.Features;

public class ChoiceModeTests
{
    [Fact]
    public void Default_IsPreserve()
    {
        Assert.Equal(ChoiceMode.Preserve, default(ChoiceMode));
    }

    [Fact]
    public void Default_SupportStatus_IsUnknown()
    {
        Assert.Equal(SupportStatus.Unknown, default(SupportStatus));
    }
}
