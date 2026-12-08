using System.Globalization;
using System.Text;
using WinForge.Core.Personalization;

namespace WinForge.Unattend.Features.Handlers;

/// <summary>
/// Cor de destaque e papel de parede de cor sólida. Ambos dependem de valores que o Windows cria no
/// primeiro logon (ex.: <c>AccentPalette</c>), então o specialize grava a parte <c>40-Colors.ps1</c> do
/// primeiro logon (<see cref="Scripts.UserOnceRunner"/>), executada no contexto de cada novo usuário.
/// Abordagem e valores do unattend-generator de C. Schneegans (MIT): Explorer\Accent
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
        sb.Append(Scripts.UserOnceRunner.RegisterFunction);
        sb.AppendLine("$apply = @'");
        sb.AppendLine(apply);
        sb.AppendLine("'@");
        sb.AppendLine("""
            $hive = Join-Path $env:SystemDrive 'Users\Default\NTUSER.DAT'
            & reg.exe load 'HKU\WinForgeColors' $hive | Out-Null
            try {
              Register-WfUserOnce 'WinForgeColors' '40-Colors.ps1' $apply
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
            var dword = RgbaDword(accentHex);
            var palette = string.Join(", ", AccentPalette(accentHex).Select(static v => v.ToString(CultureInfo.InvariantCulture)));
            sb.AppendLine(CultureInfo.InvariantCulture, $"$accent = {dword}");
            sb.AppendLine(CultureInfo.InvariantCulture, $"$colorization = {ColorizationDword(accentHex)}");
            sb.AppendLine(CultureInfo.InvariantCulture, $"[byte[]] $palette = @({palette})");
            sb.AppendLine("""
                $accentKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Accent'
                if (-not (Test-Path $accentKey)) { New-Item -Path $accentKey -Force | Out-Null }
                New-ItemProperty -Path $accentKey -Name AccentColorMenu -Value $accent -PropertyType DWord -Force | Out-Null
                New-ItemProperty -Path $accentKey -Name StartColorMenu -Value $accent -PropertyType DWord -Force | Out-Null
                # Paleta inteira: Configuracoes mostra o tom 4 (bytes 12-15); a barra usa o tom 6 (bytes 20-23).
                New-ItemProperty -Path $accentKey -Name AccentPalette -Value $palette -PropertyType Binary -Force | Out-Null
                $dwm = 'HKCU:\Software\Microsoft\Windows\DWM'
                if (-not (Test-Path $dwm)) { New-Item -Path $dwm -Force | Out-Null }
                New-ItemProperty -Path $dwm -Name AccentColor -Value $accent -PropertyType DWord -Force | Out-Null
                New-ItemProperty -Path $dwm -Name ColorizationColor -Value $colorization -PropertyType DWord -Force | Out-Null
                New-ItemProperty -Path $dwm -Name ColorizationAfterglow -Value $colorization -PropertyType DWord -Force | Out-Null
                # Cor manual: sem isso o Windows volta a escolher a cor pelo papel de parede.
                New-ItemProperty -Path 'HKCU:\Control Panel\Desktop' -Name AutoColorization -Value 0 -PropertyType DWord -Force | Out-Null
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

        // A barra relê a cor quando o executor do primeiro logon reinicia o Explorer (uma vez, no fim).
        return sb.ToString().TrimEnd();
    }

    /// <summary>ARGB (alfa C4, como o Windows) para <c>DWM\ColorizationColor</c>, como inteiro com sinal.</summary>
    public static int ColorizationDword(string hex)
    {
        var (r, g, b) = HexColor.Parse(hex);
        return unchecked((int)(0xC4000000u | (uint)r << 16 | (uint)g << 8 | b));
    }

    /// <summary>
    /// <c>AccentPalette</c> (8 tons RGBA): 3 mais claros, a cor escolhida (tom 4, o que Configurações mostra),
    /// 1 mais escuro, a cor escolhida de novo (tom 6, usado na barra/Iniciar, como o unattend-generator), 1 bem
    /// escuro e o laranja fixo do Windows.
    /// </summary>
    public static byte[] AccentPalette(string hex)
    {
        var (r, g, b) = HexColor.Parse(hex);
        var shades = new (byte R, byte G, byte B)[]
        {
            Mix(r, g, b, 255, 0.60), Mix(r, g, b, 255, 0.40), Mix(r, g, b, 255, 0.20),
            (r, g, b),
            Mix(r, g, b, 0, 0.15),
            (r, g, b),
            Mix(r, g, b, 0, 0.55),
            (0xF7, 0x63, 0x0C),
        };
        return [.. shades.SelectMany(static s => new byte[] { s.R, s.G, s.B, 0 })];
    }

    private static (byte R, byte G, byte B) Mix(byte r, byte g, byte b, byte target, double amount)
    {
        byte M(byte c) => (byte)Math.Round(c + (target - c) * amount, MidpointRounding.AwayFromZero);
        return (M(r), M(g), M(b));
    }

    private static string Crlf(string text) =>
        text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n", "\r\n", StringComparison.Ordinal);
}
