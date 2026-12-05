namespace WinForge.Core.Applications;

/// <summary>
/// Catálogo curado v4 (lista do autor, 2026-12-03; IDs conferidos com <c>winget show</c>).
/// Nenhum vem marcado. Ícones vêm de serviços públicos de favicon e ficam em cache no Studio.
/// </summary>
public static class AppLibraryCatalog
{
    public const int Version = 4;

    /// <summary>Ordem de exibição das categorias.</summary>
    public static IReadOnlyList<string> Categories { get; } = ["Runtimes", "Navegadores", "Office", "Games", "Players", "Utilitários", "IA", "IDE", "Patches"];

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
        ], IconUrl: Icon("vcredist.png")),
        new("lib.java", "Java Runtimes", "Runtimes", ["Oracle.JavaRuntimeEnvironment"], IconUrl: Icon("java.png")),
        new("lib.vulkan", "Vulkan Runtimes", "Runtimes", ["KhronosGroup.VulkanRT"], IconUrl: Icon("vulkan.png")),
        // O "Microsoft.DirectX" do winget é framework MSIX (só apps da Store): usa o redistribuível clássico.
        new("lib.directx", "DirectX Runtimes", "Runtimes", [], IconUrl: Icon("directx.png"),
            Direct: new DirectInstaller(
                Url: "https://download.microsoft.com/download/8/4/A/84A35BF1-DAFE-4AE8-82AF-AD2AE20B6B14/directx_Jun2010_redist.exe",
                Sha256: "053F76DCBB28802E23341B6A787E3B0791C0FA5C8D4D011B1044172DBF89C73B",
                Publisher: "Microsoft Corporation",
                FileName: "directx_Jun2010_redist.exe",
                MainFile: "DXSETUP.exe",
                Arguments: ["/silent"],
                Version: "9.29.1974 (junho/2010)")),
        // Recurso do Windows: instalado da própria ISO (sources\sxs) no specialize, sem download.
        new("lib.netfx3", ".NET Framework 3.5", "Runtimes", [], IconUrl: Icon("netfx3.jpg"), WindowsFeature: "NetFx3"),
        new("lib.dotnetdesktop", ".NET Desktop Runtimes", "Runtimes",
            ["Microsoft.DotNet.DesktopRuntime.8", "Microsoft.DotNet.DesktopRuntime.9", "Microsoft.DotNet.DesktopRuntime.10"],
            IconUrl: Icon("dotnetdesktop.jpg")),

        // Navegadores (destaque)
        new("lib.chrome", "Google Chrome", "Navegadores", ["Google.Chrome"], Featured: true, IconUrl: Icon("chrome.png")),
        new("lib.firefox", "Mozilla Firefox", "Navegadores", ["Mozilla.Firefox"], Featured: true, IconUrl: Icon("firefox.png")),
        new("lib.brave", "Brave Browser", "Navegadores", ["Brave.Brave"], Featured: true, IconUrl: Icon("brave.png")),
        new("lib.zen", "Zen Browser", "Navegadores", ["Zen-Team.Zen-Browser"], Featured: true, IconUrl: Icon("zen.png")),
        new("lib.waterfox", "Waterfox", "Navegadores", ["Waterfox.Waterfox"], Featured: true, IconUrl: Icon("waterfox.png")),

        // Office
        new("lib.libreoffice", "LibreOffice", "Office", ["TheDocumentFoundation.LibreOffice"], IconUrl: Icon("libreoffice.png")),
        new("lib.wpsoffice", "WPS Office", "Office", ["Kingsoft.WPSOffice"], IconUrl: Icon("wpsoffice.png")),
        new("lib.onlyoffice", "ONLYOFFICE", "Office", ["ONLYOFFICE.DesktopEditors"], IconUrl: Icon("onlyoffice.png")),

        // Games
        new("lib.discord", "Discord", "Games", ["Discord.Discord"], IconUrl: Icon("discord.png")),
        new("lib.steam", "Steam", "Games", ["Valve.Steam"], IconUrl: Icon("steam.png")),
        new("lib.epic", "Epic Games Launcher", "Games", ["EpicGames.EpicGamesLauncher"],
            IconUrl: Icon("epic.png")),
        new("lib.battlenet", "Battle.net Setup", "Games", ["Blizzard.BattleNet"], RequiresNetwork: true, IconUrl: Icon("battlenet.png")),
        new("lib.eaapp", "EA app", "Games", ["ElectronicArts.EADesktop"], IconUrl: Icon("eaapp.png")),
        new("lib.ubisoft", "Ubisoft Connect", "Games", ["Ubisoft.Connect"],
            // Ícone colorido do launcher (do repositório do Playnite, MIT).
            IconUrl: Icon("ubisoft.png")),
        new("lib.parsec", "Parsec", "Games", ["Parsec.Parsec"], IconUrl: Icon("parsec.png")),
        new("lib.hydra", "Hydra Launcher", "Games", ["HydraLauncher.Hydra"], IconUrl: Icon("hydra.png")),

        // Players
        new("lib.spotify", "Spotify", "Players", ["Spotify.Spotify"], RunAsUser: true, IconUrl: Icon("spotify.png")),
        new("lib.klite", "K-Lite Mega Codec Pack", "Players", ["CodecGuide.K-LiteCodecPack.Mega"], IconUrl: Icon("klite.png")),
        new("lib.vlc", "VLC media player", "Players", ["VideoLAN.VLC"], IconUrl: Icon("vlc.png")),
        new("lib.stremio", "Stremio", "Players", ["Stremio.Stremio"], IconUrl: Icon("stremio.png")),

        // Utilitários
        new("lib.7zip", "7-Zip", "Utilitários", ["7zip.7zip"], IconUrl: Icon("7zip.png")),
        new("lib.nanazip", "NanaZip", "Utilitários", ["M2Team.NanaZip"], IconUrl: Icon("nanazip.png")),
        new("lib.qbittorrent", "qBittorrent", "Utilitários", ["qBittorrent.qBittorrent"], IconUrl: Icon("qbittorrent.png")),
        new("lib.crystaldiskinfo", "CrystalDiskInfo", "Utilitários", ["CrystalDewWorld.CrystalDiskInfo"], IconUrl: Icon("crystaldiskinfo.png")),
        new("lib.cloudflareone", "Cloudflare One Client", "Utilitários", ["Cloudflare.Warp"], IconUrl: Icon("cloudflareone.png")),
        new("lib.greenshot", "Greenshot", "Utilitários", ["Greenshot.Greenshot"], IconUrl: Icon("greenshot.png")),
        new("lib.lightshot", "Lightshot", "Utilitários", ["Skillbrains.Lightshot"], IconUrl: Icon("lightshot.png")),
        new("lib.notepadpp", "Notepad++", "Utilitários", ["Notepad++.Notepad++"], IconUrl: Icon("notepadpp.png")),
        new("lib.winscp", "WinSCP", "Utilitários", ["WinSCP.WinSCP"], IconUrl: Icon("winscp.png")),
        // Ícone oficial do PuTTY (putty.org não tem favicon).
        new("lib.putty", "PuTTY", "Utilitários", ["PuTTY.PuTTY"], IconUrl: Icon("putty.png")),
        new("lib.git", "Git", "Utilitários", ["Git.Git"], IconUrl: Icon("git.png")),
        new("lib.nodejs", "Node.js", "Utilitários", ["OpenJS.NodeJS"], IconUrl: Icon("nodejs.png")),
        new("lib.docker", "Docker Desktop", "Utilitários", ["Docker.DockerDesktop"], IconUrl: Icon("docker.png")),
        new("lib.obs", "OBS Studio", "Utilitários", ["OBSProject.OBSStudio"], IconUrl: Icon("obs.png")),
        new("lib.dbeaver", "DBeaver Community", "Utilitários", ["DBeaver.DBeaver.Community"], IconUrl: Icon("dbeaver.png")),
        new("lib.localsend", "LocalSend", "Utilitários", ["LocalSend.LocalSend"], IconUrl: Icon("localsend.png")),
        // Portátil: o Setup Center copia para Arquivos de Programas e cria o atalho na Área de Trabalho.
        new("lib.gamingrepair", "Gaming Services Repair Tool", "Utilitários", ["Microsoft.Gaming.GamingServicesRepairTool"], IconUrl: Icon("gamingrepair.png")),
        new("lib.obsidian", "Obsidian", "Utilitários", ["Obsidian.Obsidian"], IconUrl: Icon("obsidian.jpg")),

        // IA (instaladores por usuário: o Setup Center os executa como o usuário conectado; o ChatGPT é MSIX)
        new("lib.claude", "Claude", "IA", ["Anthropic.Claude"], RunAsUser: true, IconUrl: Icon("claude.png")),
        new("lib.antigravity", "Antigravity", "IA", ["Google.Antigravity"], RunAsUser: true, IconUrl: Icon("antigravity.jpg")),
        new("lib.chatgpt", "ChatGPT", "IA", ["OpenAI.ChatGPT"], IconUrl: Icon("chatgpt.png")),
        new("lib.opencode", "OpenCode Desktop", "IA", ["Anomaly.OpenCode.Desktop"], RunAsUser: true, IconUrl: Icon("opencode.png")),

        // IDE (o winget entrega o instalador "User Setup", que não deve rodar como administrador)
        new("lib.vscode", "Visual Studio Code", "IDE", ["Microsoft.VisualStudioCode"], RunAsUser: true, IconUrl: Icon("vscode.png")),
        new("lib.vscodium", "VSCodium", "IDE", ["VSCodium.VSCodium"], RunAsUser: true, IconUrl: Icon("vscodium.png")),
        new("lib.antigravityide", "Antigravity IDE", "IDE", ["Google.AntigravityIDE"], RunAsUser: true, IconUrl: Icon("antigravityide.jpg")),

        // Patches: modificam um programa já instalado, por isso rodam por último (fase Patch), como o usuário conectado.
        // Vencord e Equicord baixam o patch na hora (precisam de internet) e não podem ir juntos.
        new("lib.equicord", "Equicord", "Patches", ["Equicord.Equilotl"], RequiresNetwork: true, RunAsUser: true, IconUrl: Icon("equicord.png"),
            Requires: "lib.discord", Excludes: "lib.vencord", RunArguments: ["-install", "-branch", "auto"], Prepare: PatchPrepare.Discord),
        new("lib.vencord", "Vencord", "Patches", ["Vendicated.Vencord"], RequiresNetwork: true, RunAsUser: true, IconUrl: Icon("vencord.png"),
            Requires: "lib.discord", Excludes: "lib.equicord", RunArguments: ["-install", "-branch", "auto"], Prepare: PatchPrepare.Discord),
        new("lib.spicetify", "Spicetify", "Patches", ["Spicetify.Spicetify"], RunAsUser: true, IconUrl: Icon("spicetify.png"),
            Requires: "lib.spotify", RunArguments: ["backup", "apply"], ZipExecutable: "spicetify.exe", Prepare: PatchPrepare.Spicetify),
    ];

    /// <summary>Ícone embutido no Studio (Assets\LibraryIcons): nenhuma requisição na web para exibir a biblioteca.</summary>
    private static string Icon(string file) => "bundled:" + file;
}
