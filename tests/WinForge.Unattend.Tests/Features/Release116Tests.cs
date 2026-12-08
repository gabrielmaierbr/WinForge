using WinForge.Core.Catalogs;
using WinForge.Core.Personalization;
using WinForge.Core.Security;
using WinForge.Unattend.Features.Handlers;
using WinForge.Unattend.Personalization;
using WinForge.Unattend.Scripts;

namespace WinForge.Unattend.Tests.Features;

/// <summary>Correções do teste da 1.1.5 no notebook (cores, teclado, primeiro logon, drivers do Windows Update, controle).</summary>
public sealed class Release116Tests
{
    [Fact]
    public void AccentPalette_BaseToneIsWhatTaskbarAndSettingsShow()
    {
        var palette = ColorThemeFeatureHandler.AccentPalette("#D13438");

        Assert.Equal(32, palette.Length);
        // Tom 4 (Configurações) e tom 6 (barra de tarefas) são a cor escolhida.
        Assert.Equal(new byte[] { 0xD1, 0x34, 0x38, 0x00 }, palette[12..16]);
        Assert.Equal(new byte[] { 0xD1, 0x34, 0x38, 0x00 }, palette[20..24]);
        // Mais claro no início, mais escuro depois do tom base.
        Assert.True(palette[0] > 0xD1 && palette[16] < 0xD1);
    }

    [Fact]
    public void ColorizationDword_ArgbWithFixedAlpha() =>
        Assert.Equal(unchecked((int)0xC4D13438), ColorThemeFeatureHandler.ColorizationDword("#D13438"));

    [Fact]
    public void ColorScript_RegistersColorsPartAndDisablesAutoColorization()
    {
        var apply = ColorThemeFeatureHandler.BuildApplyScript("#D13438", null);
        var script = ColorThemeFeatureHandler.BuildScript("#D13438", null);

        Assert.Contains("AutoColorization", apply, StringComparison.Ordinal);
        Assert.Contains("ColorizationColor", apply, StringComparison.Ordinal);
        Assert.DoesNotContain("Stop-Process", apply, StringComparison.Ordinal);
        Assert.Contains("'40-Colors.ps1'", script, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("pt-BR", "0409:00020409", "0416:00020409")]
    [InlineData("pt-BR", "0416:00010416", "0416:00010416")]
    [InlineData("es-ES", "0409:00000409", "0c0a:00000409")]
    [InlineData("xx-XX", "0409:00020409", "0409:00020409")]
    public void WithDisplayLanguage_KeyboardUsesWindowsLanguage(string ui, string input, string expected) =>
        Assert.Equal(expected, Assert.Single(KeyboardLayoutCatalog.WithDisplayLanguage([input], ui)), ignoreCase: true);

    [Fact]
    public void WithDisplayLanguage_SameLayoutTwice_KeepsOne() =>
        Assert.Equal(["0416:00010416"], KeyboardLayoutCatalog.WithDisplayLanguage(["0416:00010416", "0416:00010416"], "pt-BR"));

    [Fact]
    public void Runner_RunsPartsInOrderAndBringsExplorerBack()
    {
        var runner = UserOnceRunner.RunnerScript;

        Assert.Contains("Sort-Object Name", runner, StringComparison.Ordinal);
        Assert.Contains("& $ps -NoProfile", runner, StringComparison.Ordinal);
        Assert.Contains("Start-Process -FilePath (Join-Path $env:SystemRoot 'explorer.exe')", runner, StringComparison.Ordinal);
        Assert.DoesNotContain("Start-Process -FilePath $ps", runner, StringComparison.Ordinal);
        Assert.Contains("'WinForgeUserOnce'", UserOnceRunner.RegisterFunction, StringComparison.Ordinal);
    }

    [Fact]
    public void Plan_BlockDriverUpdatesUntilSetupEnds_TemporaryAndMarker()
    {
        var edits = SecurityPlanner.Plan(new SecuritySettings { BlockDriverUpdates = true, RestoreDriverUpdatesAfterSetup = true }).Edits;

        Assert.Contains(edits, static e => e is { Name: "ExcludeWUDriversInQualityUpdate", Value: "1", Hive: RegistryHive.Machine });
        Assert.Contains(edits, static e => e is { Name: "SearchOrderConfig", Value: "0" });
        Assert.Contains(edits, static e => e is { Name: "RestoreDriverUpdates", Value: "1" });
        Assert.All(edits, static e => Assert.Equal("updates.blockDriversDuringSetup", e.SettingId));
        Assert.Empty(ExpectedSettingsFeatureHandler.Build(edits).Values);
    }

    [Fact]
    public void Plan_BlockDriverUpdatesForGood_CheckedByConference()
    {
        var edits = SecurityPlanner.Plan(new SecuritySettings { BlockDriverUpdates = true }).Edits;

        Assert.DoesNotContain(edits, static e => e.Name == "RestoreDriverUpdates");
        Assert.Equal(2, ExpectedSettingsFeatureHandler.Build(edits).Values.Count);
    }

    [Fact]
    public void Plan_ControllerHomeIgnoresXbox_UserGameBarValue()
    {
        var edit = Assert.Single(SecurityPlanner.Plan(new SecuritySettings { ControllerHomeIgnoresXbox = true }).Edits);

        Assert.Equal(("gaming.controllerHome", RegistryHive.CurrentUser, "UseNexusForGameBarEnabled", "0"), (edit.SettingId, edit.Hive, edit.Name, edit.Value));
    }

    [Fact]
    public void ExpectedSettings_SkipSetupUpdates_NotChecked()
    {
        var edits = SecurityPlanner.Plan(new SecuritySettings { SkipSetupUpdates = true }).Edits;

        Assert.NotEmpty(edits);
        Assert.Empty(ExpectedSettingsFeatureHandler.Build(edits).Values);
    }

    [Fact]
    public void Plan_Preserve_NoDriverOrControllerEdits() =>
        Assert.DoesNotContain(SecurityPlanner.Plan(SecuritySettings.None).Edits,
            static e => e.Name is "ExcludeWUDriversInQualityUpdate" or "UseNexusForGameBarEnabled");
}
