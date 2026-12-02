using System.Text;
using WinForge.Unattend.Security;

namespace WinForge.Unattend.Tests.Security;

public class UnattendPasswordEncoderTests
{
    [Fact]
    public void Encode_LocalAccountPassword_MatchesWindowsSimFormat()
    {
        // Base64(UTF-16LE("abc" + "Password"))
        var expected = Convert.ToBase64String(Encoding.Unicode.GetBytes("abcPassword"));

        Assert.Equal(expected, UnattendPasswordEncoder.Encode("abc", UnattendPasswordKind.Password));
        Assert.Equal("YQBiAGMAUABhAHMAcwB3AG8AcgBkAA==", expected);
    }

    [Fact]
    public void Encode_AdministratorPassword_UsesAdministratorSuffix()
    {
        var encoded = UnattendPasswordEncoder.Encode("abc", UnattendPasswordKind.AdministratorPassword);
        var text = Encoding.Unicode.GetString(Convert.FromBase64String(encoded));

        Assert.Equal("abcAdministratorPassword", text);
    }

    [Theory]
    [InlineData("Senha@2026!")]
    [InlineData("com espaço e ç")]
    [InlineData("<&>\"'")]
    [InlineData("日本語🔒")]
    [InlineData("")]
    [InlineData("terminaComPassword")]
    public void Encode_ThenDecode_ReturnsOriginalUnchanged(string password)
    {
        foreach (var kind in Enum.GetValues<UnattendPasswordKind>())
        {
            var encoded = UnattendPasswordEncoder.Encode(password, kind);

            Assert.DoesNotContain(password.Length > 0 ? password : "\0", encoded, StringComparison.Ordinal);
            Assert.True(UnattendPasswordEncoder.TryDecode(encoded, kind, out var decoded));
            Assert.Equal(password, decoded);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("não é base64")]
    public void TryDecode_InvalidValue_ReturnsFalse(string encoded)
    {
        Assert.False(UnattendPasswordEncoder.TryDecode(encoded, UnattendPasswordKind.Password, out _));
    }

    [Fact]
    public void TryDecode_WrongSuffix_ReturnsFalse()
    {
        var encoded = UnattendPasswordEncoder.Encode("abc", UnattendPasswordKind.Password);

        Assert.False(UnattendPasswordEncoder.TryDecode(encoded, UnattendPasswordKind.AdministratorPassword, out _));
    }
}
