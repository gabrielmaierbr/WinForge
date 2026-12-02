namespace WinForge.Core.Applications;

/// <summary>
/// Catálogo curado v3 (lista do autor, 2026-12-01; IDs conferidos com <c>winget show</c>).
/// Nenhum vem marcado. Ícones vêm de serviços públicos de favicon e ficam em cache no Studio.
/// </summary>
public static class AppLibraryCatalog
{
    public const int Version = 3;

    /// <summary>Ordem de exibição das categorias.</summary>
    public static IReadOnlyList<string> Categories { get; } = ["Runtimes", "Navegadores", "Games", "Players", "Utilitários"];

    public static IReadOnlyList<LibraryApp> All { get; } =
    [
        // Runtimes
        new("lib.vcredist", "Visual C++ Pack", "Runtimes",
        [
            "Microsoft.VCRedist.2005.x86", "Microsoft.VCRedist.2005.x64",
            "Microsoft.VCRedist.2008.x86", "Microsoft.VCRedist.2008.x64",
            "Microsoft.VCRedist.2010.x86", "Microsoft.VCRedist.2010.x64",
            "Microsoft.VCRedist.2012.x86", "Microsoft.VCRedist.2012.x64",
            "Microsoft.VCRedist.2013.x86", "Microsoft.VCRedist.2013.x64",
            "Microsoft.VCRedist.2015+.x86", "Microsoft.VCRedist.2015+.x64",
        ], IconUrl: Google("https://visualstudio.microsoft.com/")),
        new("lib.java", "Java Runtimes", "Runtimes", ["Oracle.JavaRuntimeEnvironment"], IconUrl: Google("https://dev.java/")),
        new("lib.vulkan", "Vulkan Runtimes", "Runtimes", ["KhronosGroup.VulkanRT"], IconUrl: Google("https://www.vulkan.org/")),
        // O "Microsoft.DirectX" do winget é framework MSIX (só apps da Store): usa o redistribuível clássico.
        new("lib.directx", "DirectX Runtimes", "Runtimes", [], IconUrl: Google("https://www.microsoft.com/"),
            Direct: new DirectInstaller(
                Url: "https://download.microsoft.com/download/8/4/A/84A35BF1-DAFE-4AE8-82AF-AD2AE20B6B14/directx_Jun2010_redist.exe",
                Sha256: "053F76DCBB28802E23341B6A787E3B0791C0FA5C8D4D011B1044172DBF89C73B",
                Publisher: "Microsoft Corporation",
                FileName: "directx_Jun2010_redist.exe",
                MainFile: "DXSETUP.exe",
                Arguments: ["/silent"],
                Version: "9.29.1974 (junho/2010)")),
        new("lib.dotnetdesktop", ".NET Desktop Runtimes", "Runtimes",
            ["Microsoft.DotNet.DesktopRuntime.8", "Microsoft.DotNet.DesktopRuntime.9", "Microsoft.DotNet.DesktopRuntime.10"],
            IconUrl: Google("https://dotnet.microsoft.com/")),

        // Navegadores (destaque)
        new("lib.chrome", "Google Chrome", "Navegadores", ["Google.Chrome"], Featured: true, IconUrl: Google("https://chrome.google.com/")),
        new("lib.firefox", "Mozilla Firefox", "Navegadores", ["Mozilla.Firefox"], Featured: true, IconUrl: Google("https://www.firefox.com/")),
        new("lib.brave", "Brave Browser", "Navegadores", ["Brave.Brave"], Featured: true, IconUrl: Google("https://brave.com/")),
        new("lib.zen", "Zen Browser", "Navegadores", ["Zen-Team.Zen-Browser"], Featured: true, IconUrl: Google("https://zen-browser.app/")),
        new("lib.waterfox", "Waterfox", "Navegadores", ["Waterfox.Waterfox"], Featured: true, IconUrl: Google("https://www.waterfox.net/")),

        // Games
        new("lib.discord", "Discord", "Games", ["Discord.Discord"], IconUrl: Google("https://discord.com/")),
        new("lib.steam", "Steam", "Games", ["Valve.Steam"], IconUrl: Google("https://store.steampowered.com/")),
        new("lib.epic", "Epic Games Launcher", "Games", ["EpicGames.EpicGamesLauncher"],
            IconUrl: "https://www.google.com/s2/favicons?sz=64&domain=epicgames.com"),
        new("lib.battlenet", "Battle.net Setup", "Games", ["Blizzard.BattleNet"], RequiresNetwork: true, IconUrl: Google("https://battle.net/")),
        new("lib.eaapp", "EA app", "Games", ["ElectronicArts.EADesktop"], IconUrl: Google("https://help.ea.com/")),
        new("lib.ubisoft", "Ubisoft Connect", "Games", ["Ubisoft.Connect"],
            // Ícone colorido do launcher (repositório do Playnite, MIT), fixado no commit.
            IconUrl: "https://raw.githubusercontent.com/JosefNemec/PlayniteExtensions/e9b577a0e36c893928a3d6e4324ea613fe015f25/source/Libraries/UplayLibrary/Resources/uplayicon.png"),
        new("lib.parsec", "Parsec", "Games", ["Parsec.Parsec"], IconUrl: Google("https://parsec.app/")),
        new("lib.hydra", "Hydra Launcher", "Games", ["HydraLauncher.Hydra"], IconUrl: Google("https://hydralauncher.gg/")),

        // Players
        new("lib.spotify", "Spotify", "Players", ["Spotify.Spotify"], RunAsUser: true, IconUrl: Google("https://www.spotify.com/")),
        new("lib.klite", "K-Lite Mega Codec Pack", "Players", ["CodecGuide.K-LiteCodecPack.Mega"], IconUrl: DuckDuckGo("codecguide.com")),
        new("lib.vlc", "VLC media player", "Players", ["VideoLAN.VLC"], IconUrl: Google("https://www.videolan.org/")),
        new("lib.stremio", "Stremio", "Players", ["Stremio.Stremio"], IconUrl: Google("https://www.stremio.com/")),

        // Utilitários
        new("lib.7zip", "7-Zip", "Utilitários", ["7zip.7zip"], IconUrl: Google("https://www.7-zip.org/")),
        new("lib.qbittorrent", "qBittorrent", "Utilitários", ["qBittorrent.qBittorrent"], IconUrl: Google("https://www.qbittorrent.org/")),
        new("lib.crystaldiskinfo", "CrystalDiskInfo", "Utilitários", ["CrystalDewWorld.CrystalDiskInfo"], IconUrl: Google("https://crystalmark.info/")),
        new("lib.cloudflareone", "Cloudflare One Client", "Utilitários", ["Cloudflare.Warp"], IconUrl: Google("https://one.one.one.one/")),
        new("lib.greenshot", "Greenshot", "Utilitários", ["Greenshot.Greenshot"], IconUrl: Google("https://getgreenshot.org/")),
        new("lib.lightshot", "Lightshot", "Utilitários", ["Skillbrains.Lightshot"], IconUrl: Google("https://app.prntscr.com/")),
    ];

    private static string Google(string site) =>
        "https://www.google.com/s2/favicons?sz=64&domain_url=" + Uri.EscapeDataString(site);

    private static string DuckDuckGo(string domain) => $"https://icons.duckduckgo.com/ip3/{domain}.ico";
}
