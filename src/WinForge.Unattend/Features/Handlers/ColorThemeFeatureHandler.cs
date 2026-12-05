using System.Globalization;
using System.Text;
using WinForge.Core.Personalization;

namespace WinForge.Unattend.Features.Handlers;

/// <summary>
/// Cor de destaque e papel de parede de cor sólida. Ambos dependem de valores que o Windows cria no
/// primeiro logon (ex.: <c>AccentPalette</c>), então o specialize grava <c>Apply-Colors.ps1</c> em
/// <c>%ProgramData%\WinForge\Colors</c> e um RunOnce no perfil padrão que o executa no contexto de cada
/// novo usuário. Abordagem e valores do unattend-generator de C. Schneegans (MIT): Explorer\Accent
/// (AccentColorMenu, StartColorMenu, AccentPalette[20..23]), DWM\AccentColor (DWORD em bytes RGBA) e
/// SystemParametersInfo + SetSysColors para a cor sólida. Tema claro/escuro fica no PersonalizationPlanner.
/// </summary>
public sealed class ColorThemeFeatureHandler : IFeatureHandler
{
    public const string CommandDescription = "WinForge: cores";

    public const string Script = @"Scripts\Colors.ps1";

    public string Id => "colors";

    public void Apply(FeatureCompilationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var s = context.Project.Personalization;
        var accent = HexColor.Normalize(s.AccentColor);
        var wallpaper = s.DesktopWallpaper is null ? HexColor.Normalize(s.WallpaperColor) : null;
        if (accent is null && wallpaper is null)
        {
            SpecializeCommands.Remove(context, CommandDescription);
            return;
        }

        context.AddAsset(new GeneratedAsset(Script, BuildScript(accent, wallpaper)));
        SpecializeCommands.Upsert(context, CommandDescription, SpecializeCommands.PowerShellFile(Script));
    }

    /// <summary>DWORD do registro com os bytes R, G, B, A (little-endian), como inteiro com sinal para o PowerShell.</summary>
    public static int RgbaDword(string hex, byte alpha = 0xFF)
    {
        var (r, g, b) = HexColor.Parse(hex);
        return unchecked((int)((uint)r | (uint)g << 8 | (uint)b << 16 | (uint)alpha << 24));
    }

    /// <summary>Script do specialize: grava o script por usuário e o RunOnce no perfil padrão.</summary>
    public static string BuildScript(string? accentHex, string? wallpaperHex)
    {
        var apply = BuildApplyScript(accentHex, wallpaperHex);
        var sb = new StringBuilder();
        sb.AppendLine("# Gerado pelo WinForge (cores). Nao editar.");
        sb.AppendLine("$ErrorActionPreference = 'Continue'");
        sb.AppendLine("$dst = Join-Path $env:ProgramData 'WinForge\\Colors'");
        sb.AppendLine("New-Item -ItemType Directory -Force -Path $dst | Out-Null");
        sb.AppendLine("$applyPath = Join-Path $dst 'Apply-Colors.ps1'");
        sb.AppendLine("$apply = @'");
        sb.AppendLine(apply);
        sb.AppendLine("'@");
        sb.AppendLine("""
            Set-Content -LiteralPath $applyPath -Value $apply -Encoding UTF8
            $hive = Join-Path $env:SystemDrive 'Users\Default\NTUSER.DAT'
            & reg.exe load 'HKU\WinForgeColors' $hive | Out-Null
            try {
              $runOnce = 'Registry::HKEY_USERS\WinForgeColors\Software\Microsoft\Windows\CurrentVersion\RunOnce'
              if (-not (Test-Path -LiteralPath $runOnce)) { New-Item -Path $runOnce -Force | Out-Null }
              $cmd = 'powershell.exe -NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy Bypass -File "' + $applyPath + '"'
              New-ItemProperty -LiteralPath $runOnce -Name 'WinForgeColors' -Value $cmd -PropertyType String -Force | Out-Null
            } finally {
              [GC]::Collect()
              [GC]::WaitForPendingFinalizers()
              & reg.exe unload 'HKU\WinForgeColors' | Out-Null
            }
            """);
        return Crlf(sb.ToString());
    }

    /// <summary>Script por usuário (HKCU do próprio usuário, nunca do SYSTEM).</summary>
    public static string BuildApplyScript(string? accentHex, string? wallpaperHex)
    {
        var sb = new StringBuilder();
        sb.AppendLine("$ErrorActionPreference = 'SilentlyContinue'");
        if (accentHex is not null)
        {
            var (r, g, b) = HexColor.Parse(accentHex);
            var dword = RgbaDword(accentHex);
            sb.AppendLine(CultureInfo.InvariantCulture, $"$accent = {dword}");
            sb.AppendLine(CultureInfo.InvariantCulture, $"[byte[]] $rgba = @({r}, {g}, {b}, 255)");
            sb.AppendLine("""
                $accentKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Accent'
                if (-not (Test-Path $accentKey)) { New-Item -Path $accentKey -Force | Out-Null }
                New-ItemProperty -Path $accentKey -Name AccentColorMenu -Value $accent -PropertyType DWord -Force | Out-Null
                New-ItemProperty -Path $accentKey -Name StartColorMenu -Value $accent -PropertyType DWord -Force | Out-Null
                $palette = (Get-ItemProperty -Path $accentKey -Name AccentPalette).AccentPalette
                if (-not $palette -or $palette.Length -lt 32) {
                  # Perfil novo ainda sem paleta: 8 tons iguais à cor escolhida (o Windows recalcula ao abrir Cores).
                  $palette = [byte[]]::new(32)
                  for ($j = 0; $j -lt 8; $j++) { for ($i = 0; $i -lt 4; $i++) { $palette[$j * 4 + $i] = $rgba[$i] } }
                }
                for ($i = 0; $i -lt 4; $i++) { $palette[20 + $i] = $rgba[$i] }
                New-ItemProperty -Path $accentKey -Name AccentPalette -Value ([byte[]]$palette) -PropertyType Binary -Force | Out-Null
                $dwm = 'HKCU:\Software\Microsoft\Windows\DWM'
                if (-not (Test-Path $dwm)) { New-Item -Path $dwm -Force | Out-Null }
                New-ItemProperty -Path $dwm -Name AccentColor -Value $accent -PropertyType DWord -Force | Out-Null
                """);
        }

        if (wallpaperHex is not null)
        {
            var (r, g, b) = HexColor.Parse(wallpaperHex);
            var win32 = r | g << 8 | b << 16;
            sb.AppendLine(CultureInfo.InvariantCulture, $"$rgbText = '{r} {g} {b}'");
            sb.AppendLine(CultureInfo.InvariantCulture, $"$win32 = {win32}");
            sb.AppendLine("""
                Add-Type -Namespace WinForge -Name Desk -MemberDefinition '[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int SystemParametersInfo(int a, int b, string c, int d); [DllImport("user32.dll")] public static extern bool SetSysColors(int n, int[] e, int[] v);'
                [WinForge.Desk]::SystemParametersInfo(20, 0, '', 3) | Out-Null
                [WinForge.Desk]::SetSysColors(1, @(1), @($win32)) | Out-Null
                $wp = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Wallpapers'
                if (-not (Test-Path $wp)) { New-Item -Path $wp -Force | Out-Null }
                New-ItemProperty -Path $wp -Name BackgroundType -Value 1 -PropertyType DWord -Force | Out-Null
                Set-ItemProperty -Path 'HKCU:\Control Panel\Desktop' -Name WallPaper -Value ''
                Set-ItemProperty -Path 'HKCU:\Control Panel\Colors' -Name Background -Value $rgbText
                """);
        }

        if (accentHex is not null)
        {
            // A barra de tarefas só relê a cor de destaque ao reiniciar o Explorer (reabre sozinho).
            sb.AppendLine("Get-Process -Name explorer -ErrorAction SilentlyContinue | Where-Object { $_.SessionId -eq (Get-Process -Id $PID).SessionId } | Stop-Process -Force");
        }

        return sb.ToString().TrimEnd();
    }

    private static string Crlf(string text) =>
        text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n", "\r\n", StringComparison.Ordinal);
}
