using System.Security;
using System.Text;

namespace WinForge.Core.Shell;

/// <summary>Atalho do Menu Iniciar de um programa instalado.</summary>
public sealed record StartShortcut(string Name, string LinkPath);

/// <summary>Programa registrado (HKLM\SOFTWARE\RegisteredApplications) com as extensões e protocolos que diz abrir.</summary>
public sealed record RegisteredApp(string Name, IReadOnlyDictionary<string, string> Associations);

/// <summary>Categoria de aplicativo padrão: a primeira associação decide se o programa serve para ela.</summary>
public sealed record DefaultAppCategory(string Id, string Label, IReadOnlyList<string> Associations);

/// <summary>Escolha de padrão para uma categoria.</summary>
public sealed record DefaultAppChoice(DefaultAppCategory Category, RegisteredApp App);

/// <summary>
/// Atalhos fixados (barra de tarefas e Iniciar) e aplicativos padrão aplicados pelo Setup Center depois da fila.
/// Só gera arquivos e textos; quem grava a política é o serviço do Windows.
/// </summary>
public static class ShellDefaultsRules
{
    public const int MaxTaskbarPins = 10;

    public const int MaxStartPins = 24;

    public static IReadOnlyList<DefaultAppCategory> Categories { get; } =
    [
        new("browser", "Navegador", ["https", "http", ".htm", ".html"]),
        new("pdf", "Leitor de PDF", [".pdf"]),
        new("mail", "E-mail", ["mailto"]),
        new("music", "Música", [".mp3", ".m4a", ".wav", ".flac", ".wma"]),
        new("video", "Vídeo", [".mp4", ".mkv", ".avi", ".wmv", ".mov"]),
        new("photos", "Fotos", [".jpg", ".jpeg", ".png", ".gif", ".bmp"]),
    ];

    /// <summary>Programas que abrem a associação principal da categoria, em ordem alfabética.</summary>
    public static IReadOnlyList<RegisteredApp> Candidates(DefaultAppCategory category, IEnumerable<RegisteredApp> apps)
    {
        ArgumentNullException.ThrowIfNull(category);
        ArgumentNullException.ThrowIfNull(apps);
        return [.. apps.Where(a => a.Associations.ContainsKey(category.Associations[0]))
            .OrderBy(static a => a.Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    /// <summary>
    /// Atalho válido para fixar: arquivo .lnk dentro de uma das pastas do Menu Iniciar informadas
    /// (o Windows só fixa atalhos que existem ali).
    /// </summary>
    public static bool IsPinnable(string? linkPath, IEnumerable<string> startMenuRoots)
    {
        ArgumentNullException.ThrowIfNull(startMenuRoots);
        if (string.IsNullOrWhiteSpace(linkPath) || !linkPath.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)
            || linkPath.Contains("..", StringComparison.Ordinal) || linkPath.IndexOfAny(['"', '<', '>', '|', '\r', '\n']) >= 0)
        {
            return false;
        }

        return startMenuRoots.Any(root => linkPath.StartsWith(root.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Atalhos que só desinstalam, abrem ajuda ou site: não fazem sentido fixados.</summary>
    public static bool IsNoise(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        string[] words = ["uninstall", "desinstalar", "remover", "readme", "leia-me", "help", "ajuda", "manual", "website", "site", "license", "licença"];
        return words.Any(w => name.Contains(w, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// LayoutModification.xml só com a barra de tarefas (política "Layout de Iniciar"). <c>Replace</c> tira os fixados padrão
    /// e deixa só os escolhidos, na ordem dada.
    /// </summary>
    public static string BuildTaskbarLayout(IReadOnlyList<string> linkPaths)
    {
        ArgumentNullException.ThrowIfNull(linkPaths);
        var sb = new StringBuilder();
        sb.AppendLine("""<?xml version="1.0" encoding="utf-8"?>""");
        sb.AppendLine("""<LayoutModificationTemplate xmlns="http://schemas.microsoft.com/Start/2014/LayoutModification" xmlns:defaultlayout="http://schemas.microsoft.com/Start/2014/FullDefaultLayout" xmlns:start="http://schemas.microsoft.com/Start/2014/StartLayout" xmlns:taskbar="http://schemas.microsoft.com/Start/2014/TaskbarLayout" Version="1">""");
        sb.AppendLine("""  <CustomTaskbarLayoutCollection PinListPlacement="Replace">""");
        sb.AppendLine("""    <defaultlayout:TaskbarLayout>""");
        sb.AppendLine("""      <taskbar:TaskbarPinList>""");
        foreach (var link in linkPaths.Take(MaxTaskbarPins))
        {
            sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"""        <taskbar:DesktopApp DesktopApplicationLinkPath="{SecurityElement.Escape(EnvironmentForm(link))}" />""");
        }

        sb.AppendLine("""      </taskbar:TaskbarPinList>""");
        sb.AppendLine("""    </defaultlayout:TaskbarLayout>""");
        sb.AppendLine("""  </CustomTaskbarLayoutCollection>""");
        sb.AppendLine("""</LayoutModificationTemplate>""");
        return sb.ToString();
    }

    /// <summary>JSON da política ConfigureStartPins do Windows 11 (fixados do Iniciar, na ordem dada).</summary>
    public static string BuildStartPins(IReadOnlyList<string> linkPaths)
    {
        ArgumentNullException.ThrowIfNull(linkPaths);
        var items = linkPaths.Take(MaxStartPins).Select(static l => "{\"desktopAppLink\":" + System.Text.Json.JsonSerializer.Serialize(EnvironmentForm(l)) + "}");
        return "{\"pinnedList\":[" + string.Join(",", items) + "]}";
    }

    /// <summary>Arquivo de associações padrão (política DefaultAssociationsConfiguration), aplicado no próximo logon.</summary>
    public static string BuildDefaultAssociations(IEnumerable<DefaultAppChoice> choices)
    {
        ArgumentNullException.ThrowIfNull(choices);
        var sb = new StringBuilder();
        sb.AppendLine("""<?xml version="1.0" encoding="UTF-8"?>""");
        sb.AppendLine("<DefaultAssociations>");
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var choice in choices)
        {
            foreach (var id in choice.Category.Associations)
            {
                if (choice.App.Associations.TryGetValue(id, out var progId) && !string.IsNullOrWhiteSpace(progId) && seen.Add(id))
                {
                    sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture,
                        $"""  <Association Identifier="{SecurityElement.Escape(id)}" ProgId="{SecurityElement.Escape(progId.Trim())}" ApplicationName="{SecurityElement.Escape(choice.App.Name)}" />""");
                }
            }
        }

        sb.AppendLine("</DefaultAssociations>");
        return sb.ToString();
    }

    /// <summary>Troca as pastas do Menu Iniciar pelas variáveis (%ALLUSERSPROFILE% e %APPDATA%), como a política espera.</summary>
    public static string EnvironmentForm(string linkPath)
    {
        ArgumentNullException.ThrowIfNull(linkPath);
        const string common = @"\Microsoft\Windows\Start Menu\Programs\";
        var index = linkPath.IndexOf(common, StringComparison.OrdinalIgnoreCase);
        if (index < 0)
        {
            return linkPath;
        }

        var prefix = linkPath[..index];
        var rest = linkPath[(index + 1)..];
        return prefix.EndsWith(@"\AppData\Roaming", StringComparison.OrdinalIgnoreCase) ? @"%APPDATA%\" + rest
            : prefix.Length <= 16 && prefix.EndsWith("ProgramData", StringComparison.OrdinalIgnoreCase) ? @"%ALLUSERSPROFILE%\" + rest
            : linkPath;
    }
}
