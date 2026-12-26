using System.Globalization;
using WinForge.Core.Personalization;
using static WinForge.Unattend.Personalization.RegistryHive;
using static WinForge.Unattend.Personalization.RegistryValueKind;

namespace WinForge.Unattend.Personalization;

/// <summary>
/// Converte as escolhas em valores de registro exatos. Opções em Preserve/false não geram nada.
/// Mecanismos são candidatos (docs/01): validar por build no notebook.
/// </summary>
public static class PersonalizationPlanner
{
    private const string Advanced = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";

    public static IReadOnlyList<RegistryEdit> Plan(PersonalizationSettings s)
    {
        ArgumentNullException.ThrowIfNull(s);
        var edits = new List<RegistryEdit>();

        void Add(string id, RegistryHive hive, string key, string name, RegistryValueKind kind, string value) =>
            edits.Add(new RegistryEdit(id, hive, key, name, kind, value));

        if (s.ShowFileExtensions)
        {
            Add("explorer.extensions", DefaultUser, Advanced, "HideFileExt", DWord, "0");
        }

        if (s.OpenExplorerToThisPc)
        {
            Add("explorer.thisPc", DefaultUser, Advanced, "LaunchTo", DWord, "1");
        }

        if (s.ClassicContextMenu)
        {
            Add("explorer.classicMenu", CurrentUser,
                @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32", string.Empty, Text, string.Empty);
        }

        if (s.DisableMouseAcceleration)
        {
            Add("mouse.acceleration", DefaultUser, @"Control Panel\Mouse", "MouseSpeed", Text, "0");
            Add("mouse.acceleration", DefaultUser, @"Control Panel\Mouse", "MouseThreshold1", Text, "0");
            Add("mouse.acceleration", DefaultUser, @"Control Panel\Mouse", "MouseThreshold2", Text, "0");
        }

        if (s.RemoveEdgeDesktopShortcut)
        {
            Add("desktop.edgeShortcut", Machine, @"SOFTWARE\Policies\Microsoft\EdgeUpdate", "CreateDesktopShortcutDefault", DWord, "0");
            // Também na área de trabalho de cada usuário, no primeiro logon (como no unattend-generator).
            Add("desktop.edgeShortcut", DefaultUser, @"Software\Microsoft\Windows\CurrentVersion\RunOnce", "WinForgeEdgeShortcut", Text,
                "powershell.exe -NoProfile -NonInteractive -WindowStyle Hidden -Command \"Remove-Item -LiteralPath (Join-Path $env:USERPROFILE 'Desktop\\Microsoft Edge.lnk') -ErrorAction SilentlyContinue\"");
        }

        if (s.RemoveShortcutArrow)
        {
            // Ícone 29 (sobreposição de atalho) trocado por um ícone transparente próprio, criado pelo mesmo script no
            // specialize, antes do primeiro logon (mesmo resultado do Winhance).
            Add(BlankIcon.SettingId, Machine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Shell Icons", "29", Text, BlankIcon.RegistryPath);
        }

        if (s.HideStartRecommended)
        {
            // Política oficial só vale no Education/SE; o ambiente educacional a libera no Pro ou superior (como no Winhance).
            Add("start.hideRecommended", Machine, @"SOFTWARE\Policies\Microsoft\Windows\Explorer", "HideRecommendedSection", DWord, "1");
            Add("start.hideRecommended", Machine, @"SOFTWARE\Microsoft\PolicyManager\current\device\Start", "HideRecommendedSection", DWord, "1");
            Add("start.hideRecommended", Machine, @"SOFTWARE\Microsoft\PolicyManager\current\device\Education", "IsEducationEnvironment", DWord, "1");
        }

        if (s.HideExplorerGallery)
        {
            Add("explorer.gallery", CurrentUser, @"Software\Classes\CLSID\{e88865ea-0e1c-4e20-9aa6-edcd0212c87c}", "System.IsPinnedToNameSpaceTree", DWord, "0");
        }

        if (s.EmptyStartPins)
        {
            // Mesma política do unattend-generator de C. Schneegans: lista de fixados vazia no Windows 11.
            Add("start.emptyPins", Machine, @"SOFTWARE\Microsoft\PolicyManager\current\device\Start", "ConfigureStartPins", Text, """{"pinnedList":[]}""");
            Add("start.emptyPins", Machine, @"SOFTWARE\Microsoft\PolicyManager\current\device\Start", "ConfigureStartPins_ProviderSet", DWord, "1");
        }

        var searchMode = s.TaskbarSearch switch
        {
            TaskbarSearchMode.Hidden => "0",
            TaskbarSearchMode.IconOnly => "1",
            TaskbarSearchMode.Full => "2",
            TaskbarSearchMode.Compact => "3",
            _ => null,
        };
        if (searchMode is not null)
        {
            Add("taskbar.search", CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Search", "SearchboxTaskbarMode", DWord, searchMode);
        }

        if (s.AlignTaskbarLeft)
        {
            Add("taskbar.left", DefaultUser, Advanced, "TaskbarAl", DWord, "0");
        }

        if (s.HideTaskViewButton)
        {
            Add("taskbar.taskView", DefaultUser, Advanced, "ShowTaskViewButton", DWord, "0");
        }

        if (s.DisableWidgets)
        {
            Add("taskbar.widgets", Machine, @"SOFTWARE\Policies\Microsoft\Dsh", "AllowNewsAndInterests", DWord, "0");
        }

        if (s.ShowEndTaskInTaskbar)
        {
            Add("taskbar.endTask", DefaultUser, Advanced + @"\TaskbarDeveloperSettings", "TaskbarEndTask", DWord, "1");
        }

        if (s.DisableWebSearch)
        {
            Add("search.bing", DefaultUser, @"Software\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions", DWord, "1");
        }

        if (s.CapsLock != LockKeyState.Preserve || s.NumLock != LockKeyState.Preserve || s.ScrollLock != LockKeyState.Preserve)
        {
            // Bits: 1 = Caps, 2 = Num, 4 = Scroll. "Não alterar" conta como desligado neste valor único.
            var bits = (s.CapsLock == LockKeyState.On ? 1 : 0) | (s.NumLock == LockKeyState.On ? 2 : 0) | (s.ScrollLock == LockKeyState.On ? 4 : 0);
            var value = bits.ToString(CultureInfo.InvariantCulture);
            Add("keyboard.lockKeys", DefaultUser, @"Control Panel\Keyboard", "InitialKeyboardIndicators", Text, value);
            Add("keyboard.lockKeys", LogonScreen, @"Control Panel\Keyboard", "InitialKeyboardIndicators", Text, value);
        }

        if (s.DisableStickyKeys)
        {
            // 506 = recurso desligado e atalho Shift×5 desativado.
            Add("accessibility.stickyKeys", DefaultUser, @"Control Panel\Accessibility\StickyKeys", "Flags", Text, "506");
            Add("accessibility.stickyKeys", LogonScreen, @"Control Panel\Accessibility\StickyKeys", "Flags", Text, "506");
        }

        // Cores (mesmos valores do unattend-generator de C. Schneegans). Tema e cor na barra vão no primeiro logon
        // (HKCU): no perfil padrão o Windows os reescreve ao criar o perfil (testado no notebook em 2026-12-05).
        // Menu clássico e galeria moram em Software\Classes (UsrClass.dat), que o perfil padrão não alcança.
        // A cor de destaque e o papel de
        // parede sólido são aplicados no primeiro logon de cada usuário (ColorThemeFeatureHandler).
        const string personalize = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        if (s.ColorTheme != ColorTheme.Preserve)
        {
            var light = s.ColorTheme == ColorTheme.Light ? "1" : "0";
            Add("colors.systemTheme", CurrentUser, personalize, "SystemUsesLightTheme", DWord, light);
            Add("colors.appsTheme", CurrentUser, personalize, "AppsUseLightTheme", DWord, light);
        }

        if (s.AccentOnTaskbar)
        {
            Add("colors.accentOnTaskbar", CurrentUser, personalize, "ColorPrevalence", DWord, "1");
        }

        if (s.AccentOnTitleBars)
        {
            Add("colors.accentOnTitleBars", DefaultUser, @"Software\Microsoft\Windows\DWM", "ColorPrevalence", DWord, "1");
        }

        return edits;
    }
}
