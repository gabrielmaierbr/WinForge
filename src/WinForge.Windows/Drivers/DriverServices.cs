using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using WinForge.Application.Drivers;
using WinForge.Core.Drivers;
using WinForge.Windows.Processes;

namespace WinForge.Windows.Drivers;

/// <summary>
/// Lista os drivers de terceiros em uso neste computador sem administrador
/// (<c>Win32_PnPSignedDriver</c> com <c>oemNN.inf</c>), mais fabricante, modelo e build. Somente leitura.
/// </summary>
public static partial class DriverInventoryService
{
    public static async Task<DriverInventory> ListAsync(CancellationToken cancellationToken)
    {
        var result = await ProcessRunner.RunAsync(PowerShell.Path,
            ["-NoLogo", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-Command", Script],
            null, TimeSpan.FromSeconds(90), cancellationToken).ConfigureAwait(false);
        if (result.ExitCode != 0 || result.StandardOutput.Trim().Length == 0)
        {
            throw new InvalidOperationException("Não foi possível listar os drivers: " + result.StandardError.Trim());
        }

        return Parse(result.StandardOutput);
    }

    public static DriverInventory Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var drivers = new List<DriverInfo>();
        if (root.TryGetProperty("drivers", out var list) && list.ValueKind == JsonValueKind.Array)
        {
            foreach (var d in list.EnumerateArray())
            {
                var name = Text(d, "inf");
                if (name is null || !PublishedName().IsMatch(name))
                {
                    continue;
                }

                var devices = d.TryGetProperty("devices", out var dev) && dev.ValueKind == JsonValueKind.Array
                    ? dev.EnumerateArray().Select(static x => x.GetString()).OfType<string>().Where(static x => x.Length > 0).Distinct().ToList()
                    : [];
                drivers.Add(new DriverInfo(name.ToLowerInvariant(), Text(d, "provider") ?? "", Text(d, "class") ?? "", Text(d, "version") ?? "", Text(d, "date"), devices));
            }
        }

        return new DriverInventory(Text(root, "manufacturer") ?? "", Text(root, "model") ?? "", Text(root, "build") ?? "", Text(root, "architecture") ?? "",
            [.. drivers.OrderBy(static d => d.ClassName, StringComparer.OrdinalIgnoreCase).ThenBy(static d => d.Provider, StringComparer.OrdinalIgnoreCase)]);
    }

    /// <summary>Somente <c>oemNN.inf</c>: drivers de terceiros no Driver Store.</summary>
    [GeneratedRegex(@"^oem\d{1,5}\.inf$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    internal static partial Regex PublishedName();

    private static string? Text(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()?.Trim() : null;

    private const string Script = """
        $ErrorActionPreference = 'Stop'
        [Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)
        $cs = Get-CimInstance Win32_ComputerSystem -OperationTimeoutSec 20
        $cv = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
        $os = Get-CimInstance Win32_OperatingSystem -OperationTimeoutSec 20
        $all = @(Get-CimInstance Win32_PnPSignedDriver -OperationTimeoutSec 60 | Where-Object { $_.InfName -like 'oem*.inf' })
        $drivers = @($all | Group-Object InfName | ForEach-Object {
          $f = $_.Group[0]
          $date = $null
          if ($f.DriverDate) { $date = $f.DriverDate.ToString('yyyy-MM-dd') }
          [ordered]@{ inf = "$($_.Name)"; provider = "$($f.DriverProviderName)"; class = "$($f.DeviceClass)"; version = "$($f.DriverVersion)";
                      date = $date; devices = @($_.Group | ForEach-Object { "$($_.DeviceName)" } | Sort-Object -Unique) }
        })
        [ordered]@{ manufacturer = "$($cs.Manufacturer)"; model = "$($cs.Model)"; build = "$($cv.CurrentBuildNumber).$($cv.UBR)";
                    architecture = "$($os.OSArchitecture)"; drivers = $drivers } | ConvertTo-Json -Depth 5 -Compress
        """;
}

/// <summary>
/// Exporta pacotes com <c>pnputil /export-driver oemNN.inf &lt;pasta&gt;</c>, um por pasta.
/// Precisa de administrador: abre um único PowerShell elevado (confirmação do Windows).
/// O script é fixo; destino e nomes vão como dados em Base64 (validados aqui e no script), nunca como código.
/// Nada é alterado nos drivers instalados.
/// </summary>
public static class DriverExportService
{
    public const string ResultFile = "export-result.json";

    /// <summary>Devolve os nomes exportados com sucesso. Lança <see cref="OperationCanceledException"/> se o usuário recusar a elevação.</summary>
    public static async Task<IReadOnlyList<string>> ExportAsync(string backupRoot, IReadOnlyCollection<string> publishedNames, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(publishedNames);
        if (publishedNames.Count == 0 || publishedNames.Any(n => !DriverInventoryService.PublishedName().IsMatch(n)))
        {
            throw new ArgumentException("Lista de drivers inválida.", nameof(publishedNames));
        }

        Directory.CreateDirectory(backupRoot);
        var resultPath = Path.Combine(backupRoot, ResultFile);
        File.Delete(resultPath);

        var script = ExportScript
            .Replace("__DEST__", B64(Path.GetFullPath(backupRoot)), StringComparison.Ordinal)
            .Replace("__NAMES__", B64(string.Join('\n', publishedNames)), StringComparison.Ordinal);
        var info = new ProcessStartInfo(PowerShell.Path)
        {
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden,
        };
        foreach (var arg in new[] { "-NoLogo", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-EncodedCommand",
                     Convert.ToBase64String(Encoding.Unicode.GetBytes(script)) })
        {
            info.ArgumentList.Add(arg);
        }

        Process? process;
        try
        {
            process = Process.Start(info);
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            throw new OperationCanceledException("A permissão de administrador foi recusada.", ex);
        }

        using (process)
        {
            if (process is null)
            {
                throw new InvalidOperationException("Não foi possível iniciar a exportação.");
            }

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromMinutes(30));
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
        }

        if (!File.Exists(resultPath))
        {
            throw new InvalidOperationException("A exportação terminou sem resultado.");
        }

        using var doc = JsonDocument.Parse(await File.ReadAllTextAsync(resultPath, cancellationToken).ConfigureAwait(false));
        File.Delete(resultPath);
        return [.. doc.RootElement.EnumerateArray()
            .Where(static r => r.TryGetProperty("code", out var c) && c.GetInt32() == 0)
            .Select(static r => r.GetProperty("name").GetString())
            .OfType<string>()];
    }

    private static string B64(string text) => Convert.ToBase64String(Encoding.UTF8.GetBytes(text));

    private const string ExportScript = """
        $ErrorActionPreference = 'Continue'
        $dest = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('__DEST__'))
        $names = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('__NAMES__')) -split "`n"
        $pnputil = Join-Path $env:SystemRoot 'System32\pnputil.exe'
        $results = @()
        foreach ($n in $names) {
          if ($n -notmatch '^oem\d{1,5}\.inf$') { continue }
          $dir = Join-Path $dest ([IO.Path]::GetFileNameWithoutExtension($n).ToLowerInvariant())
          New-Item -ItemType Directory -Force -Path $dir | Out-Null
          & $pnputil /export-driver $n $dir | Out-Null
          $results += [ordered]@{ name = $n; code = $LASTEXITCODE }
        }
        ConvertTo-Json -InputObject @($results) -Compress | Set-Content -LiteralPath (Join-Path $dest 'export-result.json') -Encoding UTF8
        """;
}

/// <summary>Instala um pacote do backup: <c>pnputil /add-driver &lt;pasta&gt;\*.inf /subdirs /install</c>. Só no Setup Center, por escolha do usuário.</summary>
public sealed class PnputilDriverInstaller : IDriverInstaller
{
    public async Task<(int ExitCode, string Output)> AddAsync(string packageFolder, CancellationToken cancellationToken)
    {
        var pnputil = Path.Combine(Environment.SystemDirectory, "pnputil.exe");
        var result = await ProcessRunner.RunAsync(pnputil, ["/add-driver", Path.Combine(packageFolder, "*.inf"), "/subdirs", "/install"],
            null, TimeSpan.FromMinutes(10), cancellationToken).ConfigureAwait(false);
        return (result.ExitCode, result.StandardOutput + result.StandardError);
    }
}

internal static class PowerShell
{
    public static string Path => System.IO.Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
}
