namespace WinForge.Core.Applications;

/// <summary>Preparações conhecidas antes de um patch (o Setup Center só aceita estas).</summary>
public static class PatchPrepare
{
    /// <summary>Vencord/Equicord: espera a 1ª atualização do Discord e o fecha pelo PID.</summary>
    public const string Discord = "discord";

    /// <summary>Spicetify: instala a CLI no PATH do usuário, abre o Spotify até criar o prefs e o fecha pelo PID.</summary>
    public const string Spicetify = "spicetify";

    public static bool IsKnown(string? prepare) => prepare is Discord or Spicetify;
}
