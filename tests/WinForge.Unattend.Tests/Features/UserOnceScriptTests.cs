using System.Diagnostics;
using WinForge.Core.Personalization;
using WinForge.Unattend.Features.Handlers;
using WinForge.Unattend.Personalization;
using WinForge.Unattend.Scripts;

namespace WinForge.Unattend.Tests.Features;

public sealed class UserOnceScriptTests
{
    private static readonly PersonalizationSettings DarkClassicGallery = new()
    {
        ColorTheme = ColorTheme.Dark,
        ClassicContextMenu = true,
        HideExplorerGallery = true,
        OpenExplorerToThisPc = true,
    };

    [Fact]
    public void Plan_ClassicMenuAndGallery_GoToFirstLogon()
    {
        var edits = PersonalizationPlanner.Plan(DarkClassicGallery);

        Assert.All(edits.Where(static e => e.Key.StartsWith(@"Software\Classes", StringComparison.Ordinal)),
            static e => Assert.Equal(RegistryHive.CurrentUser, e.Hive));
        Assert.Contains(edits, static e => e is { SettingId: "explorer.thisPc", Hive: RegistryHive.DefaultUser });
    }

    [Fact]
    public void Build_CurrentUserEdits_UserScriptAndRunOnceNotInSpecializeList()
    {
        var script = PersonalizationScriptBuilder.Build(PersonalizationPlanner.Plan(DarkClassicGallery), removeEdgeShortcutFile: false);

        // Uma parte do primeiro logon, registrada no executor único (um RunOnce só, partes em sequência).
        Assert.Contains("$userPart = '10-Personalization.ps1'", script, StringComparison.Ordinal);
        Assert.Contains("Register-WfUserOnce 'WinForgeDefault' $userPart $userBody", script, StringComparison.Ordinal);
        Assert.Contains("'WinForgeUserOnce'", script, StringComparison.Ordinal);
        Assert.DoesNotContain("WinForgePersonalization'", script, StringComparison.Ordinal);
        // Valor padrão vazio pela API do .NET: o reg.exe no PowerShell 5.1 perdia o '' e gravava "/f".
        Assert.Contains("$k.SetValue('', [string]$e.Value", script, StringComparison.Ordinal);
        Assert.DoesNotContain("/ve", script, StringComparison.Ordinal);
        // Lista do specialize (Hive = ...) não leva valores do usuário.
        Assert.DoesNotContain("Hive = 'CurrentUser'", script, StringComparison.Ordinal);
        Assert.Contains("Hive = 'DefaultUser'", script, StringComparison.Ordinal);
        Assert.All(script, static ch => Assert.True(ch < 128, $"não ASCII: {ch}"));
    }

    [Fact]
    public void Build_OnlyUserEdits_StillLoadsDefaultHiveForRunOnce()
    {
        var script = PersonalizationScriptBuilder.Build(PersonalizationPlanner.Plan(new PersonalizationSettings { ClassicContextMenu = true }), false);

        Assert.Contains("(Test-Path variable:userPart)", script, StringComparison.Ordinal);
        Assert.Contains(@"reg.exe load 'HKU\WinForgeDefault'", script, StringComparison.Ordinal);
    }

    [Fact]
    public void Build_Scripts_ParseWithoutPowerShellErrors()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var edits = PersonalizationPlanner.Plan(DarkClassicGallery);
        var temp = Path.Combine(Path.GetTempPath(), "wf-useronce-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(temp);
        try
        {
            var specialize = Path.Combine(temp, "specialize.ps1");
            var user = Path.Combine(temp, "user.ps1");
            File.WriteAllText(specialize, PersonalizationScriptBuilder.Build(edits, false), new System.Text.UTF8Encoding(true));
            File.WriteAllText(user, RegistryScriptBuilder.BuildUserScript("WinForgeTest", [.. edits.Where(static e => e.Hive == RegistryHive.CurrentUser)]),
                new System.Text.UTF8Encoding(true));
            var extras = new Dictionary<string, string>
            {
                ["runner.ps1"] = UserOnceRunner.RunnerScript,
                ["colors.ps1"] = ColorThemeFeatureHandler.BuildScript("#D13438", "#202020"),
                ["colors-apply.ps1"] = ColorThemeFeatureHandler.BuildApplyScript("#D13438", "#202020"),
                ["wallpaper.ps1"] = WallpaperFeatureHandler.BuildScript(@"C:\WinForge\fundo.jpg", WallpaperFit.Fill, @"C:\WinForge\bloqueio.jpg"),
            };
            foreach (var (name, body) in extras)
            {
                File.WriteAllText(Path.Combine(temp, name), body, new System.Text.UTF8Encoding(true));
            }

            // Só o analisador de sintaxe do PowerShell: nada é executado.
            const string check = "$bad = 0; foreach ($f in @(Get-ChildItem -LiteralPath $env:WF_DIR -Filter *.ps1 | ForEach-Object FullName)) { $e = $null; [void][System.Management.Automation.Language.Parser]::ParseFile($f, [ref]$null, [ref]$e); foreach ($x in $e) { [Console]::Error.WriteLine(\"${f}: $($x.Message) linha $($x.Extent.StartLineNumber)\"); $bad++ } }; exit $bad";
            var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
            };
            foreach (var a in new[] { "-NoProfile", "-NonInteractive", "-Command", check })
            {
                info.ArgumentList.Add(a);
            }

            info.Environment["WF_DIR"] = temp;
            using var p = Process.Start(info)!;
            var err = p.StandardError.ReadToEnd();
            p.WaitForExit(60_000);
            Assert.True(p.ExitCode == 0, err);
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }
}
