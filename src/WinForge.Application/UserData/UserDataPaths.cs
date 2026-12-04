using WinForge.Core.UserData;

namespace WinForge.Application.UserData;

/// <summary>
/// Pastas do usuário atual usadas no backup e na restauração. <see cref="Folders"/> usa os Ids de
/// <see cref="UserDataCatalog.Folders"/>. Nos testes, tudo aponta para pastas temporárias.
/// </summary>
public sealed record UserDataPaths(IReadOnlyDictionary<string, string> Folders, string LocalAppData, string RoamingAppData)
{
    /// <summary>Pastas do usuário que roda o programa. <paramref name="downloads"/> vem do Windows (pasta conhecida).</summary>
    public static UserDataPaths ForCurrentUser(string? downloads)
    {
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return new UserDataPaths(
            new Dictionary<string, string>
            {
                ["folder.desktop"] = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                ["folder.documents"] = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                ["folder.pictures"] = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
                ["folder.downloads"] = downloads is { Length: > 0 } ? downloads : Path.Combine(profile, "Downloads"),
                ["folder.music"] = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
                ["folder.videos"] = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
            },
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));
    }

    public string Expand(string path) =>
        path.Replace("%LOCALAPPDATA%", LocalAppData, StringComparison.OrdinalIgnoreCase)
            .Replace("%APPDATA%", RoamingAppData, StringComparison.OrdinalIgnoreCase);

    public string? Folder(string id) => Folders.TryGetValue(id, out var path) && path.Length > 0 ? path : null;
}
