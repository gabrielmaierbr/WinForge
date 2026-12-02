using System.Xml.Linq;
using WinForge.Unattend.Tests.Fixtures;
using WinForge.Unattend.Xml;

namespace WinForge.Unattend.Tests.Xml;

public class UnattendReaderTests
{
    [Fact]
    public void Parse_ThenWrite_PreservesCommentsUnknownComponentsAndExtensions()
    {
        var original = UnattendReader.Parse(Samples.ImportedWithExtensions);

        var reparsed = UnattendReader.Parse(UnattendWriter.ToText(original));

        Assert.True(XNode.DeepEquals(original.Xml.Root, reparsed.Xml.Root));
        var text = UnattendWriter.ToText(reparsed);
        Assert.Contains("comentário do autor original", text, StringComparison.Ordinal);
        Assert.Contains("Microsoft-Windows-Deployment", text, StringComparison.Ordinal);
        Assert.Contains("schneegans.de", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Parse_WithDtd_IsRejected()
    {
        var ex = Assert.Throws<UnattendFormatException>(() => UnattendReader.Parse(Samples.WithDtd));
        Assert.IsType<System.Xml.XmlException>(ex.InnerException);
    }

    [Theory]
    [InlineData(Samples.WrongRoot)]
    [InlineData(Samples.WrongNamespace)]
    [InlineData("<unattend")]
    [InlineData("")]
    public void Parse_NotUnattend_Throws(string text)
    {
        Assert.Throws<UnattendFormatException>(() => UnattendReader.Parse(text));
    }

    [Fact]
    public void CreateEmpty_HasUnattendRootAndWcmDeclaration()
    {
        var text = UnattendWriter.ToText(UnattendDocument.CreateEmpty());

        Assert.Contains("<unattend xmlns:wcm=\"http://schemas.microsoft.com/WMIConfig/2002/State\"", text, StringComparison.Ordinal);
        Assert.Contains("xmlns=\"urn:schemas-microsoft-com:unattend\"", text, StringComparison.Ordinal);
        Assert.DoesNotContain("\uFEFF", text, StringComparison.Ordinal);
    }
}
