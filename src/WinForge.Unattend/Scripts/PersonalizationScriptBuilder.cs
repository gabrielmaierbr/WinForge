using WinForge.Core.Personalization;
using WinForge.Unattend.Personalization;

namespace WinForge.Unattend.Scripts;

/// <summary>Script de personalização (perfil padrão, HKLM, tela de logon).</summary>
public static class PersonalizationScriptBuilder
{
    public static string Build(IReadOnlyList<RegistryEdit> edits, bool removeEdgeShortcutFile)
    {
        ArgumentNullException.ThrowIfNull(edits);
        var steps = new List<ScriptStep>();
        if (removeEdgeShortcutFile)
        {
            steps.Add(ScriptStep.RemoveEdgeDesktopShortcut);
        }

        if (edits.Any(static e => e.SettingId == BlankIcon.SettingId))
        {
            steps.Add(ScriptStep.CreateBlankIcon);
        }

        return RegistryScriptBuilder.Build("personalizacao", "Personalization.log", edits, steps);
    }
}
