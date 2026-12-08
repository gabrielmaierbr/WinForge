using WinForge.Core.Text;

namespace WinForge.Core.Tests.Text;

public sealed class PhoneFormatTests
{
    [Theory]
    [InlineData("11987654321", "32", "(11) 9 8765-4321")]
    [InlineData("1133334444", "32", "(11) 3333-4444")]
    [InlineData("119", "32", "(11) 9")]
    [InlineData("08001234567", "32", "0800 123 4567")]
    [InlineData("(11) 9 8765-43210000", "32", "(11) 9 8765-4321")]
    [InlineData("2025550123", "244", "(202) 555-0123")]
    [InlineData("912345678", "193", "912 345 678")]
    [InlineData("+55 11 98765-4321", "32", "+55 11 98765-4321")]
    [InlineData("030 1234", "94", "030 1234")]
    [InlineData("", "32", "")]
    public void Format_CountryMask_FormatsNationalNumber(string input, string geoId, string expected)
    {
        Assert.Equal(expected, PhoneFormat.Format(input, geoId));
    }
}
