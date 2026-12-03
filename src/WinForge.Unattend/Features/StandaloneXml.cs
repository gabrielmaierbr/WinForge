using System.Globalization;
using System.Xml.Linq;
using WinForge.Unattend.Xml;
using static WinForge.Unattend.Xml.UnattendNames;

namespace WinForge.Unattend.Features;

/// <summary>
/// XML exportado sozinho (sem a ISO do WinForge): os scripts gerados vão dentro do próprio arquivo, num elemento
/// <c>Extensions</c> que o Windows ignora, e o primeiro comando do specialize os grava em
/// <c>%SystemDrive%\WinForgeDeployment</c> a partir da cópia que o Setup mantém em <c>%WINDIR%\Panther\unattend.xml</c>
/// (mesma técnica do unattend-generator de C. Schneegans). Os outros comandos ficam iguais aos da ISO.
/// Imagens, aplicativos, drivers e o Setup Center não cabem no XML: continuam só na ISO.
/// </summary>
public static class StandaloneXml
{
    public static readonly XNamespace Ns = "https://github.com/gabrielmaierbr/WinForge/unattend";

    public const string ExtractDescription = "WinForge: extrair scripts";

    private const string Deployment = "Microsoft-Windows-Deployment";

    /// <summary>Lê o XML de Panther e executa o ExtractScript embutido (o script usa <c>$x</c>).</summary>
    public const string ExtractCommand =
        "powershell.exe -NoProfile -ExecutionPolicy Bypass -Command \"$x=New-Object xml;$x.Load($env:windir+'\\Panther\\unattend.xml');iex $x.unattend.Extensions.ExtractScript\"";

    /// <summary>Grava cada File em WinForgeDeployment (UTF-8 com BOM, CRLF), sem sobrescrever o que a ISO já trouxe.</summary>
    public const string ExtractScript = """
        $root = Join-Path $env:SystemDrive 'WinForgeDeployment'
        $logDir = Join-Path $env:ProgramData 'WinForge\Logs'
        New-Item -ItemType Directory -Force -Path $logDir | Out-Null
        $utf8 = New-Object System.Text.UTF8Encoding($true)
        $count = 0
        foreach ($f in @($x.unattend.Extensions.File)) {
          $rel = $f.GetAttribute('path')
          if (-not $rel -or $rel.Contains('..') -or [IO.Path]::IsPathRooted($rel)) { continue }
          $path = Join-Path $root $rel
          if (Test-Path -LiteralPath $path) { continue }
          New-Item -ItemType Directory -Force -Path (Split-Path $path) | Out-Null
          [IO.File]::WriteAllText($path, ($f.InnerText -replace "`r?`n", "`r`n"), $utf8)
          $count++
        }
        ('{0:o} {1} arquivo(s) extraido(s) do XML' -f (Get-Date), $count) | Add-Content -Path (Join-Path $logDir 'Extract.log') -Encoding UTF8
        """;

    /// <summary>Cópia do documento com os arquivos embutidos e o comando de extração como primeiro do specialize.</summary>
    public static UnattendDocument Embed(UnattendDocument document, IReadOnlyList<GeneratedAsset> assets, string architecture)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(assets);
        var copy = document.Clone();
        Strip(copy, architecture);
        if (assets.Count == 0)
        {
            return copy;
        }

        copy.Root.Add(new XElement(Ns + "Extensions",
            new XElement(Ns + "ExtractScript", Normalize(ExtractScript)),
            assets.Select(static a => new XElement(Ns + "File", new XAttribute("path", a.RelativePath), Normalize(a.Content)))));

        copy.EnsureWcmNamespace();
        var component = ComponentLocator.GetOrCreate(copy, Passes.Specialize, Deployment, architecture);
        var list = XmlPath.GetOrCreate(component, "RunSynchronous");
        foreach (var existing in list.Elements(U("RunSynchronousCommand")))
        {
            var order = existing.Element(U("Order"));
            if (order is not null && int.TryParse(order.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n))
            {
                order.Value = (n + 1).ToString(CultureInfo.InvariantCulture);
            }
        }

        list.AddFirst(new XElement(U("RunSynchronousCommand"),
            new XAttribute(Wcm + "action", "add"),
            new XElement(U("Order"), "1"),
            new XElement(U("Description"), ExtractDescription),
            new XElement(U("Path"), ExtractCommand)));
        return copy;
    }

    /// <summary>Tira arquivos embutidos e o comando de extração (ex.: XML exportado e importado de novo).</summary>
    public static void Strip(UnattendDocument document, string architecture)
    {
        ArgumentNullException.ThrowIfNull(document);
        document.Root.Elements(Ns + "Extensions").Remove();
        ComponentLocator.Find(document, Passes.Specialize, Deployment, architecture)?
            .Element(U("RunSynchronous"))?
            .Elements(U("RunSynchronousCommand"))
            .FirstOrDefault(static c => (string?)c.Element(U("Description")) == ExtractDescription)?
            .Remove();
    }

    private static string Normalize(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal);
}
