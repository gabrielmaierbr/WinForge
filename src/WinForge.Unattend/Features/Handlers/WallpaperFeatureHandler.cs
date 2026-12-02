using System.Globalization;
using System.Text;
using WinForge.Core.Personalization;
using WinForge.Core.Validation;

namespace WinForge.Unattend.Features.Handlers;

/// <summary>
/// Papel de parede (docs/01 §4.4.11): as imagens vão para <c>Assets\Wallpapers</c> na mídia;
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
        if (s.DesktopWallpaper is { } d)
        {
            desktop = "desktop" + Path.GetExtension(d).ToLowerInvariant();
            context.AddFile(new MediaFile(d, Path.Combine(AssetFolder, desktop)));
        }

        if (s.LockScreenWallpaper is { } l)
        {
            lockScreen = "lockscreen" + Path.GetExtension(l).ToLowerInvariant();
            context.AddFile(new MediaFile(l, Path.Combine(AssetFolder, lockScreen)));
        }

        context.AddAsset(new GeneratedAsset(Script, BuildScript(desktop, s.WallpaperFit, lockScreen)));
        SpecializeCommands.Upsert(context, CommandDescription, SpecializeCommands.PowerShellFile(Script));
        context.Report(new ValidationIssue("personalization.wallpaper.requiresMedia", "personalization",
            "O papel de parede vai dentro da ISO e é aplicado aos usuários criados na instalação.", ValidationSeverity.Warning));
    }

    public static string BuildScript(string? desktopFile, WallpaperFit fit, string? lockScreenFile)
    {
        var (style, tile) = WallpaperFiles.Registry(fit);
        var sb = new StringBuilder();
        sb.AppendLine("# Gerado pelo WinForge (papel de parede). Nao editar. Gravar na midia em UTF-8 com BOM.");
        sb.AppendLine("$ErrorActionPreference = 'Continue'");
        sb.AppendLine(CultureInfo.InvariantCulture, $"$desktopFile = {Q(desktopFile ?? string.Empty)}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"$lockFile = {Q(lockScreenFile ?? string.Empty)}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"$style = {Q(style)}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"$tile = {Q(tile)}");
        sb.AppendLine("""
            $logDir = Join-Path $env:ProgramData 'WinForge\Logs'
            New-Item -ItemType Directory -Force -Path $logDir | Out-Null
            $log = Join-Path $logDir 'Wallpaper.log'
            function Write-WfLog([string]$message) { ('{0:o} {1}' -f (Get-Date), $message) | Add-Content -Path $log -Encoding UTF8 }

            $src = Join-Path $env:SystemDrive 'WinForgeDeployment\Assets\Wallpapers'
            $dst = Join-Path $env:ProgramData 'WinForge\Wallpapers'
            New-Item -ItemType Directory -Force -Path $dst | Out-Null
            Copy-Item -Path (Join-Path $src '*') -Destination $dst -Force
            Write-WfLog "Imagens copiadas para $dst"

            if ($desktopFile -ne '') {
              $image = Join-Path $dst $desktopFile
              # Aplicado na primeira entrada de cada usuario, no contexto dele.
              $apply = @"
            `$ErrorActionPreference = 'SilentlyContinue'
            Set-ItemProperty -Path 'HKCU:\Control Panel\Desktop' -Name WallpaperStyle -Value '$style'
            Set-ItemProperty -Path 'HKCU:\Control Panel\Desktop' -Name TileWallpaper -Value '$tile'
            Add-Type -Namespace WinForge -Name Wp -MemberDefinition '[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int SystemParametersInfo(int a, int b, string c, int d);'
            [WinForge.Wp]::SystemParametersInfo(20, 0, '$image', 3) | Out-Null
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

            Write-WfLog 'Fim: papel de parede'
            """);
        return sb.ToString().Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n", "\r\n", StringComparison.Ordinal);
    }

    private static string Q(string value) => "'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";
}
