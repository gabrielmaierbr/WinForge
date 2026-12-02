using WinForge.Unattend.Personalization;

namespace WinForge.Unattend.Scripts;

/// <summary>Script de personalização (perfil padrão, HKLM, tela de logon).</summary>
public static class PersonalizationScriptBuilder
{
    public static string Build(IReadOnlyList<RegistryEdit> edits, bool removeEdgeShortcutFile) =>
        RegistryScriptBuilder.Build("personalizacao", "Personalization.log", edits,
            removeEdgeShortcutFile ? [ScriptStep.RemoveEdgeDesktopShortcut] : []);
}
