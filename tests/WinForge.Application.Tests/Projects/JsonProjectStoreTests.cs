using WinForge.Application.Projects;
using WinForge.Core.Accounts;
using WinForge.Core.Features;
using WinForge.Core.Project;

namespace WinForge.Application.Tests.Projects;

public sealed class JsonProjectStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "WinForgeTests", Guid.NewGuid().ToString("N"));

    private string PathFor(string name) => Path.Combine(_dir, name + JsonProjectStore.FileExtension);

    private static WinForgeProject Sample() => new()
    {
        Name = "Financeiro",
        Locale = new LocaleSettings(ChoiceMode.Custom, "pt-BR", ["0416:00010416"], "pt-BR", "pt-BR"),
        ComputerName = new ComputerNameSettings(ComputerNameMode.Manual, "FIN-01"),
        TimeZone = new TimeZoneSettings(ChoiceMode.Custom, "E. South America Standard Time"),
        Accounts = new AccountsSettings(AccountCreationMode.Predefined,
            [new LocalAccountDefinition("tecnico", "Técnico TI", LocalAccountGroup.Administrators)]),
    };

    [Fact]
    public async Task SaveThenLoad_RoundTripsProject()
    {
        var project = Sample();
        var path = PathFor("p");

        await JsonProjectStore.SaveAsync(project, path, CancellationToken.None);
        var loaded = await JsonProjectStore.LoadAsync(path, CancellationToken.None);

        Assert.Equal(project.ProjectId, loaded.ProjectId);
        Assert.Equal(project.Name, loaded.Name);
        Assert.Equal(project.Locale.InputLocales, loaded.Locale.InputLocales);
        Assert.Equal(project.ComputerName, loaded.ComputerName);
        Assert.Equal(project.TimeZone, loaded.TimeZone);
        Assert.Equal(project.Accounts.Accounts, loaded.Accounts.Accounts);
        Assert.Single(Directory.GetFiles(_dir));
    }

    [Fact]
    public async Task Save_WritesCamelCaseEnumsAndNoPasswordField()
    {
        var path = PathFor("p");

        await JsonProjectStore.SaveAsync(Sample(), path, CancellationToken.None);
        var text = await File.ReadAllTextAsync(path);

        Assert.Contains("\"schemaVersion\": 1", text, StringComparison.Ordinal);
        Assert.Contains("\"mode\": \"predefined\"", text, StringComparison.Ordinal);
        Assert.DoesNotContain("password\"", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Load_NewerSchema_Throws()
    {
        var path = PathFor("novo");
        Directory.CreateDirectory(_dir);
        await File.WriteAllTextAsync(path, "{\"schemaVersion\": 99}");

        var ex = await Assert.ThrowsAsync<ProjectFileException>(() => JsonProjectStore.LoadAsync(path, CancellationToken.None));
        Assert.Contains("mais nova", ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"schemaVersion\": \"1\"}")]
    [InlineData("não é json")]
    [InlineData("[1,2]")]
    public async Task Load_InvalidFile_Throws(string content)
    {
        var path = PathFor("ruim");
        Directory.CreateDirectory(_dir);
        await File.WriteAllTextAsync(path, content);

        await Assert.ThrowsAsync<ProjectFileException>(() => JsonProjectStore.LoadAsync(path, CancellationToken.None));
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }
}
