using System.Text.Json;
using System.Text.Json.Nodes;
using WinForge.Application.Projects;
using WinForge.Core.Accounts;
using WinForge.Core.Debloat;
using WinForge.Core.Project;

namespace WinForge.Application.Tests.Projects;

public sealed class ProjectPresetsTests
{
    public static TheoryData<string> Ids => [.. ProjectPresets.All.Select(preset => preset.Id)];

    [Theory]
    [MemberData(nameof(Ids))]
    public async Task LoadAsync_Preset_HasNoIsoNoUsersAndKnownDebloat(string id)
    {
        var project = await ProjectPresets.LoadAsync(id, CancellationToken.None);

        Assert.Equal(SourceIsoSettings.None, project.SourceIso);
        Assert.Equal(WindowsTarget.Unknown, project.Target);
        Assert.Equal(AccountsSettings.Default, project.Accounts);
        Assert.False(project.NeedsSetupCenter);
        Assert.NotEmpty(project.Debloat.SelectedIds);
        var known = DebloatCatalog.All.Select(item => item.Id).ToHashSet();
        Assert.All(project.Debloat.SelectedIds, selected => Assert.Contains(selected, known));
    }

    /// <summary>Campo com nome errado no JSON seria ignorado em silêncio: tudo que o modelo diz precisa sobreviver ao salvar.</summary>
    [Theory]
    [MemberData(nameof(Ids))]
    public async Task LoadAsync_Preset_EveryFieldIsApplied(string id)
    {
        await using var raw = typeof(ProjectPresets).Assembly.GetManifestResourceStream($"WinForge.Presets.{id}.winforge.json");
        Assert.NotNull(raw);
        var expected = JsonNode.Parse(raw)!;

        var project = await ProjectPresets.LoadAsync(id, CancellationToken.None);
        var actual = JsonSerializer.SerializeToNode(project, JsonProjectStore.Options)!;

        AssertContains(expected, actual, "$");
    }

    [Fact]
    public async Task LoadAsync_SamePresetTwice_GetsNewProjectIds()
    {
        var first = await ProjectPresets.LoadAsync("privacy", CancellationToken.None);
        var second = await ProjectPresets.LoadAsync("privacy", CancellationToken.None);

        Assert.NotEqual(first.ProjectId, second.ProjectId);
    }

    [Fact]
    public async Task LoadAsync_PrivacyPreset_KeepsWindowsProtection()
    {
        var security = (await ProjectPresets.LoadAsync("privacy", CancellationToken.None)).Security;

        Assert.False(security.DisableSmartScreenWindows);
        Assert.False(security.DisableSmartScreenEdge);
        Assert.False(security.DisableSmartAppControl);
        Assert.True(security.DisableDiagnosticData);
        Assert.True(security.DisableWindowsAi);
    }

    [Fact]
    public async Task LoadAsync_GamingPreset_KeepsXboxApps()
    {
        var project = await ProjectPresets.LoadAsync("gaming", CancellationToken.None);

        Assert.DoesNotContain("debloat.xboxApps", project.Debloat.SelectedIds);
        Assert.DoesNotContain("debloat.gameAssist", project.Debloat.SelectedIds);
        Assert.True(project.Security.GamingHighScheduling);
    }

    [Fact]
    public async Task LoadAsync_UnknownPreset_Throws() =>
        await Assert.ThrowsAsync<ArgumentException>(() => ProjectPresets.LoadAsync("nada", CancellationToken.None));

    private static void AssertContains(JsonNode? expected, JsonNode? actual, string path)
    {
        if (expected is JsonObject expectedObject)
        {
            var actualObject = Assert.IsType<JsonObject>(actual);
            foreach (var (name, value) in expectedObject)
            {
                Assert.True(actualObject.ContainsKey(name), $"{path}.{name} não existe no projeto");
                AssertContains(value, actualObject[name], $"{path}.{name}");
            }

            return;
        }

        Assert.True(JsonNode.DeepEquals(expected, actual), $"{path}: esperado {expected?.ToJsonString()}, obtido {actual?.ToJsonString()}");
    }
}
