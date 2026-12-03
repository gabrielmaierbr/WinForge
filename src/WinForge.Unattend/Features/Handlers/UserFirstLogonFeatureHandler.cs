using System.Globalization;
using System.Text;
using WinForge.Core.Features;
using WinForge.Core.Personalization;

namespace WinForge.Unattend.Features.Handlers;

/// <summary>
/// Ajustes que o Windows só respeita no perfil já criado de cada usuário (como o "UserOnce" do
/// unattend-generator de C. Schneegans, MIT): país ou região (<c>Set-WinHomeLocation</c>), efeitos visuais
/// (<c>VisualFXSetting</c>) e pastas do Iniciar (<c>VisiblePlaces</c>). O specialize grava os valores de
/// cada efeito em HKLM, o script por usuário em <c>%ProgramData%\WinForge\FirstLogon</c> e um RunOnce no
/// perfil padrão que o executa no primeiro logon de cada novo usuário.
/// </summary>
public sealed class UserFirstLogonFeatureHandler : IFeatureHandler
{
    public const string CommandDescription = "WinForge: primeiro logon";

    public const string Script = @"Scripts\FirstLogon.ps1";

    private const string VisualEffectsKey = @"Registry::HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects";

    public string Id => "firstLogon";

    public void Apply(FeatureCompilationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var script = BuildScript(context.Project.Locale.Mode == ChoiceMode.Custom ? context.Project.Locale.GeoLocation : null,
            context.Project.Personalization);
        if (script is null)
        {
            SpecializeCommands.Remove(context, CommandDescription);
            return;
        }

        context.AddAsset(new GeneratedAsset(Script, script));
        SpecializeCommands.Upsert(context, CommandDescription, SpecializeCommands.PowerShellFile(Script));
    }

    /// <summary>Efeitos ligados conforme o modo (Melhor aparência = todos, Melhor desempenho = nenhum).</summary>
    public static (VisualEffect Enabled, int Setting)? ResolveEffects(PersonalizationSettings s)
    {
        ArgumentNullException.ThrowIfNull(s);
        return s.VisualEffects switch
        {
            VisualEffectsMode.BestAppearance => (VisualEffectCatalog.All, 1),
            VisualEffectsMode.BestPerformance => (VisualEffect.None, 2),
            VisualEffectsMode.Custom => (s.CustomVisualEffects, 3),
            _ => null,
        };
    }

    /// <summary>Script do specialize; nulo quando não há nada a aplicar.</summary>
    public static string? BuildScript(string? geoLocation, PersonalizationSettings s)
    {
        ArgumentNullException.ThrowIfNull(s);
        var effects = ResolveEffects(s);
        var geo = int.TryParse(geoLocation, NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : (int?)null;
        if (geo is null && effects is null && !s.CustomStartFolders)
        {
            return null;
        }

        var user = new StringBuilder();
        user.AppendLine("$ErrorActionPreference = 'SilentlyContinue'");
        if (geo is not null)
        {
            user.AppendLine(CultureInfo.InvariantCulture, $"Set-WinHomeLocation -GeoId {geo}");
        }

        if (effects is { } e)
        {
            user.AppendLine("$fx = 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\VisualEffects'");
            user.AppendLine("if (-not (Test-Path $fx)) { New-Item -Path $fx -Force | Out-Null }");
            user.AppendLine(CultureInfo.InvariantCulture, $"New-ItemProperty -Path $fx -Name VisualFXSetting -Value {e.Setting} -PropertyType DWord -Force | Out-Null");
        }

        if (s.CustomStartFolders)
        {
            user.AppendLine("$start = 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Start'");
            user.AppendLine("if (-not (Test-Path $start)) { New-Item -Path $start -Force | Out-Null }");
            user.AppendLine(CultureInfo.InvariantCulture,
                $"New-ItemProperty -Path $start -Name VisiblePlaces -Value ([Convert]::FromBase64String('{VisualEffectCatalog.VisiblePlaces(s.StartFolders)}')) -PropertyType Binary -Force | Out-Null");
        }

        var sb = new StringBuilder();
        sb.AppendLine("# Gerado pelo WinForge (primeiro logon). Nao editar.");
        sb.AppendLine("$ErrorActionPreference = 'Continue'");
        if (effects is { } fx)
        {
            foreach (var (effect, _) in VisualEffectCatalog.Effects)
            {
                var on = fx.Enabled.HasFlag(effect) ? 1 : 0;
                sb.AppendLine(CultureInfo.InvariantCulture,
                    $"Set-ItemProperty -LiteralPath '{VisualEffectsKey}\\{effect}' -Name 'DefaultValue' -Value {on} -Type DWord -Force");
            }
        }

        sb.AppendLine("$dst = Join-Path $env:ProgramData 'WinForge\\FirstLogon'");
        sb.AppendLine("New-Item -ItemType Directory -Force -Path $dst | Out-Null");
        sb.AppendLine("$applyPath = Join-Path $dst 'Apply-FirstLogon.ps1'");
        sb.AppendLine("$apply = @'");
        sb.AppendLine(user.ToString().TrimEnd());
        sb.AppendLine("'@");
        sb.AppendLine("""
            Set-Content -LiteralPath $applyPath -Value $apply -Encoding UTF8
            $hive = Join-Path $env:SystemDrive 'Users\Default\NTUSER.DAT'
            & reg.exe load 'HKU\WinForgeFirstLogon' $hive | Out-Null
            try {
              $runOnce = 'Registry::HKEY_USERS\WinForgeFirstLogon\Software\Microsoft\Windows\CurrentVersion\RunOnce'
              if (-not (Test-Path -LiteralPath $runOnce)) { New-Item -Path $runOnce -Force | Out-Null }
              $cmd = 'powershell.exe -NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy Bypass -File "' + $applyPath + '"'
              New-ItemProperty -LiteralPath $runOnce -Name 'WinForgeFirstLogon' -Value $cmd -PropertyType String -Force | Out-Null
            } finally {
              [GC]::Collect()
              [GC]::WaitForPendingFinalizers()
              & reg.exe unload 'HKU\WinForgeFirstLogon' | Out-Null
            }
            """);
        return sb.ToString().Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n", "\r\n", StringComparison.Ordinal);
    }
}
