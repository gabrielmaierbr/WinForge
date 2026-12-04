using WinForge.Core.Security;

namespace WinForge.Core.Tests.Security;

public class SysMainRulesTests
{
    [Theory]
    [InlineData(new[] { "SSD", "HDD" }, true)]
    [InlineData(new[] { "SSD" }, false)]
    [InlineData(new[] { "SSD", "SSD" }, false)]
    [InlineData(new[] { "SSD", "Unspecified" }, null)]
    [InlineData(new string[0], null)]
    public void Recommended_ByMediaTypes_ExpectedAdvice(string[] media, bool? expected)
    {
        Assert.Equal(expected, SysMainRules.Recommended(media));
    }
}
