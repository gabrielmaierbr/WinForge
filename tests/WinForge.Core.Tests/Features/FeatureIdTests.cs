using WinForge.Core.Features;

namespace WinForge.Core.Tests.Features;

public class FeatureIdTests
{
    [Theory]
    [InlineData("locale.display")]
    [InlineData("security.deviceEncryption")]
    [InlineData("setup.bypassTpm")]
    [InlineData("post.network")]
    [InlineData("tools.driverBackup")]
    public void TryParse_ValidId_ReturnsTrue(string value)
    {
        var ok = FeatureId.TryParse(value, out var id);

        Assert.True(ok);
        Assert.Equal(value, id.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("locale")]
    [InlineData("Locale.display")]
    [InlineData("locale.")]
    [InlineData(".display")]
    [InlineData("locale..display")]
    [InlineData("locale.display-name")]
    [InlineData("locale.1display")]
    [InlineData("locale display")]
    public void TryParse_InvalidId_ReturnsFalse(string? value)
    {
        Assert.False(FeatureId.TryParse(value, out _));
    }

    [Fact]
    public void Parse_InvalidId_ThrowsFormatException()
    {
        Assert.Throws<FormatException>(() => FeatureId.Parse("invalido"));
    }

    [Fact]
    public void Equality_SameValue_AreEqual()
    {
        Assert.Equal(FeatureId.Parse("computer.name"), FeatureId.Parse("computer.name"));
    }
}
