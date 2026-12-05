using WinForge.Core.Applications;

namespace WinForge.Windows.Installers;

/// <summary>
/// Scripts fixos (ASCII) rodados como o usuário conectado antes de um patch. O único valor variável
/// (a pasta do pacote) entra como parâmetro <c>-Source</c> via ArgumentList, nunca concatenado.
/// Programas são fechados só pelo PID dos processos com o nome do alvo.
/// </summary>
public static class PatchPreparation
{
    public static string ScriptFor(string prepare) => prepare switch
    {
        PatchPrepare.Discord => Normalize(DiscordScript),
        PatchPrepare.Spicetify => Normalize(SpicetifyScript),
        _ => throw new InvalidOperationException($"Preparação de patch desconhecida: {prepare}"),
    };

    private static string Normalize(string script) => script.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n", "\r\n", StringComparison.Ordinal);

    private const string Common = """
        $ErrorActionPreference = 'Continue'
        $logDir = Join-Path $env:ProgramData 'WinForge\Logs'
        $log = Join-Path $logDir 'Patches.log'
        function Write-WfLog([string]$message) {
          try { ('{0:o} {1}' -f (Get-Date), $message) | Add-Content -Path $log -Encoding UTF8 -ErrorAction Stop } catch { }
        }
        function Close-ByPid([string]$name) {
          foreach ($p in @(Get-Process -Name $name -ErrorAction SilentlyContinue)) {
            Write-WfLog ("Fechando {0} (PID {1})" -f $name, $p.Id)
            Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue
          }
          $deadline = (Get-Date).AddSeconds(20)
          while ((Get-Process -Name $name -ErrorAction SilentlyContinue) -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 500 }
        }

        """;

    /// <summary>Discord instalado? Espera a 1ª atualização (janela principal, até 2 min) e fecha pelo PID.</summary>
    public const string DiscordScript = "param([string]$Source)\n" + Common + """
        $discord = Join-Path $env:LOCALAPPDATA 'Discord'
        if (-not (Get-ChildItem -LiteralPath $discord -Directory -Filter 'app-*' -ErrorAction SilentlyContinue)) {
          Write-WfLog 'Discord nao encontrado em %LOCALAPPDATA%\Discord: patch cancelado'
          exit 1
        }

        $deadline = (Get-Date).AddMinutes(2)
        while ((Get-Date) -lt $deadline) {
          $running = @(Get-Process -Name 'Discord' -ErrorAction SilentlyContinue)
          if ($running.Count -eq 0) { break }
          if ($running | Where-Object { $_.MainWindowTitle -and $_.MainWindowTitle -notmatch 'Updat' }) { Start-Sleep -Seconds 5; break }
          Start-Sleep -Seconds 2
        }

        Close-ByPid 'Discord'
        Write-WfLog 'Discord fechado: aplicando o patch'
        exit 0
        """;

    /// <summary>
    /// Copia a CLI para <c>%LOCALAPPDATA%\spicetify</c> e põe no PATH do usuário (comando <c>spicetify</c>, como o
    /// instalador oficial). Abre o Spotify até o <c>prefs</c> existir (até 90 s) e fecha pelo PID.
    /// </summary>
    public const string SpicetifyScript = "param([string]$Source)\n" + Common + """
        $dest = Join-Path $env:LOCALAPPDATA 'spicetify'
        New-Item -ItemType Directory -Force -Path $dest | Out-Null
        Copy-Item -Path (Join-Path $Source '*') -Destination $dest -Recurse -Force
        $userPath = [Environment]::GetEnvironmentVariable('Path', 'User')
        if (-not (($userPath -split ';') -contains $dest)) {
          $newPath = if ([string]::IsNullOrEmpty($userPath)) { $dest } else { $userPath.TrimEnd(';') + ';' + $dest }
          [Environment]::SetEnvironmentVariable('Path', $newPath, 'User')
        }
        Write-WfLog "Spicetify instalado em $dest (PATH do usuario)"

        $spotify = Join-Path $env:APPDATA 'Spotify\Spotify.exe'
        if (-not (Test-Path -LiteralPath $spotify)) {
          Write-WfLog 'Spotify nao encontrado em %APPDATA%\Spotify: patch cancelado'
          exit 1
        }

        $prefs = Join-Path $env:APPDATA 'Spotify\prefs'
        Write-WfLog 'Abrindo o Spotify para criar a configuracao'
        Start-Process -FilePath $spotify | Out-Null
        $deadline = (Get-Date).AddSeconds(90)
        while (-not (Test-Path -LiteralPath $prefs) -and (Get-Date) -lt $deadline) { Start-Sleep -Seconds 1 }
        Start-Sleep -Seconds 5
        Close-ByPid 'Spotify'
        if (-not (Test-Path -LiteralPath $prefs)) {
          Write-WfLog 'O Spotify nao criou o arquivo prefs: patch cancelado'
          exit 1
        }

        Write-WfLog 'Spotify fechado: aplicando o Spicetify'
        exit 0
        """;
}
