using System.Globalization;
using System.Text;
using WinForge.Core.Personalization;
using WinForge.Core.Validation;

namespace WinForge.Unattend.Features.Handlers;

/// <summary>
/// Papel de parede (docs/01 §4.4.11): as imagens vão para <c>Assets\Wallpapers</c> na mídia (ou são baixadas por URL);
/// no specialize <c>Scripts\Wallpaper.ps1</c> copia para <c>%ProgramData%\WinForge\Wallpapers</c>,
/// grava o papel de parede no perfil padrão e um RunOnce que o aplica no contexto de cada novo usuário
/// (SystemParametersInfo — nunca HKCU do SYSTEM). Tela de bloqueio: PersonalizationCSP (experimental).
/// </summary>
public sealed class WallpaperFeatureHandler : IFeatureHandler
{
    public const string CommandDescription = "WinForge: papel de parede";

    public const string Script = @"Scripts\Wallpaper.ps1";

    public const string AssetFolder = @"Assets\Wallpapers";

    public string Id => "wallpaper";

    public void Apply(FeatureCompilationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var s = context.Project.Personalization;
        if (!s.HasWallpaper)
        {
            SpecializeCommands.Remove(context, CommandDescription);
            return;
        }

        string? desktop = null;
        string? lockScreen = null;
        string? desktopUrl = null;
        string? lockUrl = null;
        if (s.DesktopWallpaper is { } d)
        {
            if (WallpaperFiles.IsUrl(d))
            {
                desktopUrl = d;
                desktop = "desktop" + WallpaperFiles.UrlExtension(d);
            }
            else
            {
                desktop = "desktop" + Path.GetExtension(d).ToLowerInvariant();
                context.AddFile(new MediaFile(d, Path.Combine(AssetFolder, desktop)));
            }
        }

        if (s.LockScreenWallpaper is { } l)
        {
            if (WallpaperFiles.IsUrl(l))
            {
                lockUrl = l;
                lockScreen = "lockscreen" + WallpaperFiles.UrlExtension(l);
            }
            else
            {
                lockScreen = "lockscreen" + Path.GetExtension(l).ToLowerInvariant();
                context.AddFile(new MediaFile(l, Path.Combine(AssetFolder, lockScreen)));
            }
        }

        context.AddAsset(new GeneratedAsset(Script, BuildScript(desktop, s.WallpaperFit, lockScreen, desktopUrl, lockUrl)));
        SpecializeCommands.Upsert(context, CommandDescription, SpecializeCommands.PowerShellFile(Script));
        context.Report(new ValidationIssue("personalization.wallpaper.requiresMedia", "personalization",
            desktopUrl is not null || lockUrl is not null
                ? "Imagem por URL: baixada durante a instalação (precisa de internet; a da área de trabalho tenta de novo na primeira entrada de cada usuário)."
                : "O papel de parede vai dentro da ISO e é aplicado aos usuários criados na instalação.",
            ValidationSeverity.Warning));
    }

    /// <summary>
    /// Script do specialize. Com URL, baixa a imagem (TLS 1.2, 3 tentativas); se não houver internet, a área de
    /// trabalho é baixada de novo na primeira entrada de cada usuário. A URL entra só como literal com aspas simples.
    /// </summary>
    public static string BuildScript(string? desktopFile, WallpaperFit fit, string? lockScreenFile, string? desktopUrl = null, string? lockScreenUrl = null)
    {
        var (style, tile) = WallpaperFiles.Registry(fit);
        var sb = new StringBuilder();
        sb.AppendLine("# Gerado pelo WinForge (papel de parede). Nao editar. Gravar na midia em UTF-8 com BOM.");
        sb.AppendLine("$ErrorActionPreference = 'Continue'");
        sb.AppendLine(CultureInfo.InvariantCulture, $"$desktopFile = {Q(desktopFile ?? string.Empty)}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"$lockFile = {Q(lockScreenFile ?? string.Empty)}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"$desktopUrl = {Q(desktopUrl ?? string.Empty)}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"$lockUrl = {Q(lockScreenUrl ?? string.Empty)}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"$style = {Q(style)}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"$tile = {Q(tile)}");
        sb.AppendLine("""
            $logDir = Join-Path $env:ProgramData 'WinForge\Logs'
            New-Item -ItemType Directory -Force -Path $logDir | Out-Null
            $log = Join-Path $logDir 'Wallpaper.log'
            function Write-WfLog([string]$message) { ('{0:o} {1}' -f (Get-Date), $message) | Add-Content -Path $log -Encoding UTF8 }
            function Get-WfImage([string]$url, [string]$path) {
              [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
              for ($i = 1; $i -le 3; $i++) {
                try {
                  Invoke-WebRequest -Uri $url -OutFile $path -UseBasicParsing -TimeoutSec 30
                  if ((Test-Path -LiteralPath $path) -and (Get-Item -LiteralPath $path).Length -gt 0) { Write-WfLog "Imagem baixada: $url"; return $true }
                } catch {
                  Write-WfLog "Tentativa $i de baixar $url falhou - $($_.Exception.Message)"
                }
                Start-Sleep -Seconds 10
              }
              Remove-Item -LiteralPath $path -Force -ErrorAction SilentlyContinue
              return $false
            }

            $src = Join-Path $env:SystemDrive 'WinForgeDeployment\Assets\Wallpapers'
            $dst = Join-Path $env:ProgramData 'WinForge\Wallpapers'
            New-Item -ItemType Directory -Force -Path $dst | Out-Null
            if (Test-Path -LiteralPath $src) {
              Copy-Item -Path (Join-Path $src '*') -Destination $dst -Force
              Write-WfLog "Imagens copiadas para $dst"
            }
            if ($desktopUrl -ne '') { Get-WfImage $desktopUrl (Join-Path $dst $desktopFile) | Out-Null }
            if ($lockUrl -ne '') { Get-WfImage $lockUrl (Join-Path $dst $lockFile) | Out-Null }

            if ($desktopFile -ne '') {
              $image = Join-Path $dst $desktopFile
              # Aplicado na primeira entrada de cada usuario, no contexto dele. Sem a imagem (URL sem internet
              # na instalacao), baixa para a pasta do usuario.
              $apply = @"
            `$ErrorActionPreference = 'SilentlyContinue'
            `$image = '$image'
            `$url = '$desktopUrl'
            if (-not (Test-Path -LiteralPath `$image) -and `$url -ne '') {
              [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
              `$mine = Join-Path `$env:LOCALAPPDATA 'WinForge'
              New-Item -ItemType Directory -Force -Path `$mine | Out-Null
              `$image = Join-Path `$mine '$desktopFile'
              for (`$i = 1; `$i -le 3 -and -not (Test-Path -LiteralPath `$image); `$i++) {
                try { Invoke-WebRequest -Uri `$url -OutFile `$image -UseBasicParsing -TimeoutSec 30 } catch { Start-Sleep -Seconds 10 }
              }
              if (-not (Test-Path -LiteralPath `$image)) { exit 0 }
              Set-ItemProperty -Path 'HKCU:\Control Panel\Desktop' -Name Wallpaper -Value `$image
            }
            Set-ItemProperty -Path 'HKCU:\Control Panel\Desktop' -Name WallpaperStyle -Value '$style'
            Set-ItemProperty -Path 'HKCU:\Control Panel\Desktop' -Name TileWallpaper -Value '$tile'
            Add-Type -Namespace WinForge -Name Wp -MemberDefinition '[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int SystemParametersInfo(int a, int b, string c, int d);'
            [WinForge.Wp]::SystemParametersInfo(20, 0, `$image, 3) | Out-Null
            "@
              $applyPath = Join-Path $dst 'Apply-Wallpaper.ps1'
              Set-Content -LiteralPath $applyPath -Value $apply -Encoding UTF8

              $hive = Join-Path $env:SystemDrive 'Users\Default\NTUSER.DAT'
              & reg.exe load 'HKU\WinForgeDefault' $hive | Out-Null
              if ($LASTEXITCODE -ne 0) { Write-WfLog "Falha ao carregar o perfil padrao: $hive" }
              try {
                $desk = 'Registry::HKEY_USERS\WinForgeDefault\Control Panel\Desktop'
                New-ItemProperty -LiteralPath $desk -Name Wallpaper -Value $image -PropertyType String -Force | Out-Null
                New-ItemProperty -LiteralPath $desk -Name WallpaperStyle -Value $style -PropertyType String -Force | Out-Null
                New-ItemProperty -LiteralPath $desk -Name TileWallpaper -Value $tile -PropertyType String -Force | Out-Null
                $runOnce = 'Registry::HKEY_USERS\WinForgeDefault\Software\Microsoft\Windows\CurrentVersion\RunOnce'
                if (-not (Test-Path -LiteralPath $runOnce)) { New-Item -Path $runOnce -Force | Out-Null }
                $cmd = 'powershell.exe -NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy Bypass -File "' + $applyPath + '"'
                New-ItemProperty -LiteralPath $runOnce -Name 'WinForgeWallpaper' -Value $cmd -PropertyType String -Force | Out-Null
                Write-WfLog "Papel de parede definido para novos usuarios: $image (estilo $style)"
              } catch {
                Write-WfLog "FALHA papel de parede - $($_.Exception.Message)"
              } finally {
                [GC]::Collect()
                [GC]::WaitForPendingFinalizers()
                & reg.exe unload 'HKU\WinForgeDefault' | Out-Null
              }
            }

            if ($lockFile -ne '') {
              $lock = Join-Path $dst $lockFile
              if (-not (Test-Path -LiteralPath $lock)) {
                Write-WfLog "Tela de bloqueio sem imagem: $lock"
              } else {
                try {
                  $csp = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\PersonalizationCSP'
                  if (-not (Test-Path $csp)) { New-Item -Path $csp -Force | Out-Null }
                  New-ItemProperty -Path $csp -Name LockScreenImagePath -Value $lock -PropertyType String -Force | Out-Null
                  New-ItemProperty -Path $csp -Name LockScreenImageUrl -Value $lock -PropertyType String -Force | Out-Null
                  New-ItemProperty -Path $csp -Name LockScreenImageStatus -Value 1 -PropertyType DWord -Force | Out-Null
                  Write-WfLog "Tela de bloqueio definida: $lock"
                } catch {
                  Write-WfLog "FALHA tela de bloqueio - $($_.Exception.Message)"
                }
              }
            }

            Write-WfLog 'Fim: papel de parede'
            """);
        return sb.ToString().Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n", "\r\n", StringComparison.Ordinal);
    }

    private static string Q(string value) => "'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";
}
