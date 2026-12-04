using System.Text.Json;
using WinForge.Core.UserData;

namespace WinForge.Core.Tests.UserData;

public sealed class ChromiumBookmarksTests
{
    public const string Sample = """
        {
          "checksum": "abc",
          "roots": {
            "bookmark_bar": { "type": "folder", "name": "Barra", "children": [
              { "type": "url", "name": "Banco <Itaú> & Cia", "url": "https://itau.com.br/?a=1&b=2", "date_added": "13300000000000000" },
              { "type": "folder", "name": "Trabalho", "children": [
                { "type": "url", "name": "", "url": "https://example.com" }
              ] }
            ] },
            "other": { "type": "folder", "name": "Outros", "children": [] },
            "synced": { "type": "folder", "name": "Celular", "children": [
              { "type": "url", "name": "Notícias", "url": "https://g1.globo.com" }
            ] }
          },
          "version": 1
        }
        """;

    [Fact]
    public void Count_NestedFolders_CountsOnlyLinks() => Assert.Equal(3, ChromiumBookmarks.Count(Sample));

    [Fact]
    public void ToNetscapeHtml_Sample_EscapesAndKeepsStructure()
    {
        var html = ChromiumBookmarks.ToNetscapeHtml(Sample, "Favoritos — Chrome");

        Assert.StartsWith("<!DOCTYPE NETSCAPE-Bookmark-file-1>", html, StringComparison.Ordinal);
        Assert.Contains("HREF=\"https://itau.com.br/?a=1&amp;b=2\"", html, StringComparison.Ordinal);
        Assert.Contains("Banco &lt;Ita&#250;&gt; &amp; Cia", html, StringComparison.Ordinal);
        Assert.Contains("PERSONAL_TOOLBAR_FOLDER=\"true\">Barra de favoritos</H3>", html, StringComparison.Ordinal);
        Assert.Contains(">Trabalho</H3>", html, StringComparison.Ordinal);
        Assert.Contains(">https://example.com</A>", html, StringComparison.Ordinal);
        Assert.Contains("ADD_DATE=\"1655526400\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Outros favoritos", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Count_NotBookmarksFile_Throws() =>
        Assert.ThrowsAny<JsonException>(() => ChromiumBookmarks.Count("{\"a\":1}"));

    [Theory]
    [InlineData("bookmarks.chrome.Profile 1", "bookmarks.chrome.Profile_1")]
    [InlineData("folder.desktop", "folder.desktop")]
    public void FolderName_Id_IsSafe(string id, string expected) => Assert.Equal(expected, UserDataCatalog.FolderName(id));
}
