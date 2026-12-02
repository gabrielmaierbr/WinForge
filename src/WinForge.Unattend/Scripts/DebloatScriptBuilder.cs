using System.Text;
using WinForge.Core.Debloat;

namespace WinForge.Unattend.Scripts;

/// <summary>
/// Gera o script de remoção executado no specialize (antes da criação dos perfis).
/// Só contém os identificadores dos itens escolhidos; cada resultado vai para o log.
/// Não usa curingas amplos, não toma posse de pastas protegidas.
/// </summary>
public static class DebloatScriptBuilder
{
    public static string Build(IReadOnlyList<DebloatItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var targets = items.SelectMany(static i => i.Targets).ToList();

        var sb = new StringBuilder();
        sb.AppendLine("# Gerado pelo WinForge (catalogo de debloat v" + DebloatCatalog.Version + "). Nao editar. Gravar na midia em UTF-8 com BOM.");
        sb.AppendLine("# Itens: " + string.Join(", ", items.Select(static i => i.Label)));
        sb.AppendLine("$ErrorActionPreference = 'Continue'");
        sb.AppendLine("$logDir = Join-Path $env:ProgramData 'WinForge\\Logs'");
        sb.AppendLine("New-Item -ItemType Directory -Force -Path $logDir | Out-Null");
        sb.AppendLine("$log = Join-Path $logDir 'Debloat.log'");
        sb.AppendLine("function Write-WfLog([string]$message) { ('{0:o} {1}' -f (Get-Date), $message) | Add-Content -Path $log -Encoding UTF8 }");
        sb.AppendLine("Write-WfLog 'Inicio do debloat'");
        sb.AppendLine();

        sb.AppendLine("$packages = @(" + List(targets, DebloatTargetKind.AppxPackage) + ")");
        sb.AppendLine("$capabilities = @(" + List(targets, DebloatTargetKind.Capability) + ")");
        sb.AppendLine("$features = @(" + List(targets, DebloatTargetKind.OptionalFeature) + ")");
        sb.AppendLine("$removeOneDriveSetup = $" + targets.Any(static t => t.Kind == DebloatTargetKind.OneDriveSetup).ToString().ToLowerInvariant());
        sb.AppendLine();

        sb.AppendLine("""
            if ($packages.Count -gt 0) {
              $provisioned = @(Get-AppxProvisionedPackage -Online)
              foreach ($name in $packages) {
                $found = @($provisioned | Where-Object { $_.DisplayName -eq $name })
                if ($found.Count -eq 0) { Write-WfLog "AppX nao presente: $name"; continue }
                foreach ($p in $found) {
                  try { Remove-AppxProvisionedPackage -Online -PackageName $p.PackageName -ErrorAction Stop | Out-Null; Write-WfLog "AppX removido: $name" }
                  catch { Write-WfLog "AppX falhou: $name - $($_.Exception.Message)" }
                }
              }
            }

            if ($capabilities.Count -gt 0) {
              $installed = @(Get-WindowsCapability -Online | Where-Object { $_.State -eq 'Installed' })
              foreach ($prefix in $capabilities) {
                $found = @($installed | Where-Object { $_.Name.StartsWith($prefix, [System.StringComparison]::OrdinalIgnoreCase) })
                if ($found.Count -eq 0) { Write-WfLog "Capability nao presente: $prefix"; continue }
                foreach ($c in $found) {
                  try { Remove-WindowsCapability -Online -Name $c.Name -ErrorAction Stop | Out-Null; Write-WfLog "Capability removida: $($c.Name)" }
                  catch { Write-WfLog "Capability falhou: $($c.Name) - $($_.Exception.Message)" }
                }
              }
            }

            foreach ($name in $features) {
              $state = Get-WindowsOptionalFeature -Online -FeatureName $name -ErrorAction SilentlyContinue
              if (-not $state -or $state.State -ne 'Enabled') { Write-WfLog "Recurso nao presente ou ja desativado: $name"; continue }
              try { Disable-WindowsOptionalFeature -Online -FeatureName $name -NoRestart -ErrorAction Stop | Out-Null; Write-WfLog "Recurso desativado: $name" }
              catch { Write-WfLog "Recurso falhou: $name - $($_.Exception.Message)" }
            }

            if ($removeOneDriveSetup) {
              $hive = Join-Path $env:SystemDrive 'Users\Default\NTUSER.DAT'
              & reg.exe load 'HKU\WinForgeDefault' $hive | Out-Null
              try {
                & reg.exe delete 'HKU\WinForgeDefault\Software\Microsoft\Windows\CurrentVersion\Run' /v 'OneDriveSetup' /f 2>$null | Out-Null
                Write-WfLog 'OneDrive: instalacao automatica removida do perfil padrao'
              } finally {
                [GC]::Collect()
                & reg.exe unload 'HKU\WinForgeDefault' | Out-Null
              }
            }

            Write-WfLog 'Fim do debloat'
            """);
        return sb.ToString().Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n", "\r\n", StringComparison.Ordinal);
    }

    private static string List(IEnumerable<DebloatTarget> targets, DebloatTargetKind kind) =>
        string.Join(", ", targets.Where(t => t.Kind == kind).Select(static t => Quote(t.Identifier)).Distinct(StringComparer.Ordinal));

    private static string Quote(string value) => "'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";
}
