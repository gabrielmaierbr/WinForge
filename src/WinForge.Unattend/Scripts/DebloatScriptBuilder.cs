using System.Text;
using WinForge.Core.Debloat;

namespace WinForge.Unattend.Scripts;

/// <summary>
/// Gera o script de remoção executado no specialize (antes da criação dos perfis).
/// Comandos e passos extras iguais aos do unattend-generator de C. Schneegans (MIT):
/// AppX provisionado com <c>-AllUsers</c>, capability pelo nome antes do "~" (estados diferentes de
/// NotPresent/Removed), recurso opcional com <c>-Remove</c> (apaga o payload) e passos que impedem a
/// volta de OneDrive, Teams, Outlook, Dev Home, Copilot e do Bloco de Notas moderno.
/// Só contém os identificadores dos itens escolhidos; cada resultado vai para o log.
/// </summary>
public static class DebloatScriptBuilder
{
    public static string Build(IReadOnlyList<DebloatItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var targets = items.SelectMany(static i => i.Targets).ToList();
        var custom = targets.Where(static t => t.Kind == DebloatTargetKind.Custom).Select(static t => t.Identifier).ToHashSet(StringComparer.Ordinal);
        var oneDrive = targets.Any(static t => t.Kind == DebloatTargetKind.OneDriveSetup);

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
        sb.AppendLine();

        sb.AppendLine("""
            if ($packages.Count -gt 0) {
              $provisioned = @(Get-AppxProvisionedPackage -Online)
              foreach ($name in $packages) {
                $found = @($provisioned | Where-Object { $_.DisplayName -eq $name })
                if ($found.Count -eq 0) { Write-WfLog "AppX nao presente: $name"; continue }
                foreach ($p in $found) {
                  try { Remove-AppxProvisionedPackage -AllUsers -Online -PackageName $p.PackageName -ErrorAction Stop | Out-Null; Write-WfLog "AppX removido: $name" }
                  catch { Write-WfLog "AppX falhou: $name - $($_.Exception.Message)" }
                }
              }
            }

            if ($capabilities.Count -gt 0) {
              $present = @(Get-WindowsCapability -Online | Where-Object { $_.State -notin @('NotPresent', 'Removed') })
              foreach ($name in $capabilities) {
                $found = @($present | Where-Object { ($_.Name -split '~')[0] -eq $name })
                if ($found.Count -eq 0) { Write-WfLog "Capability nao presente: $name"; continue }
                foreach ($c in $found) {
                  try { Remove-WindowsCapability -Online -Name $c.Name -ErrorAction Stop | Out-Null; Write-WfLog "Capability removida: $($c.Name)" }
                  catch { Write-WfLog "Capability falhou: $($c.Name) - $($_.Exception.Message)" }
                }
              }
            }

            if ($features.Count -gt 0) {
              $enabled = @(Get-WindowsOptionalFeature -Online | Where-Object { $_.State -notin @('Disabled', 'DisabledWithPayloadRemoved') })
              foreach ($name in $features) {
                if (-not ($enabled | Where-Object { $_.FeatureName -eq $name })) { Write-WfLog "Recurso nao presente ou ja desativado: $name"; continue }
                try { Disable-WindowsOptionalFeature -Online -FeatureName $name -Remove -NoRestart -ErrorAction Stop | Out-Null; Write-WfLog "Recurso desativado e removido: $name" }
                catch { Write-WfLog "Recurso falhou: $name - $($_.Exception.Message)" }
              }
            }
            """);

        // Passos fixos no computador (HKLM / arquivos do sistema).
        if (oneDrive)
        {
            sb.AppendLine("""

                @(
                  (Join-Path $env:SystemDrive 'Users\Default\AppData\Roaming\Microsoft\Windows\Start Menu\Programs\OneDrive.lnk')
                  (Join-Path $env:SystemRoot 'System32\OneDriveSetup.exe')
                  (Join-Path $env:SystemRoot 'SysWOW64\OneDriveSetup.exe')
                ) | Where-Object { [System.IO.File]::Exists($_) } | ForEach-Object {
                  try { Remove-Item -LiteralPath $_ -Force -ErrorAction Stop; Write-WfLog "OneDrive: apagado $_" }
                  catch { Write-WfLog "OneDrive: falha ao apagar $_ - $($_.Exception.Message)" }
                }
                """);
        }

        if (custom.Contains("teams"))
        {
            sb.AppendLine("""

                & reg.exe add 'HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Communications' /v ConfigureChatAutoInstall /t REG_DWORD /d 0 /f | Out-Null
                Write-WfLog 'Teams: reinstalacao automatica desativada'
                """);
        }

        if (custom.Contains("notepadModern"))
        {
            sb.AppendLine("""

                # Devolve "Novo > Documento de texto" ao Bloco de Notas classico.
                & reg.exe add 'HKCR\.txt\ShellNew' /v ItemName /t REG_EXPAND_SZ /d '@C:\Windows\system32\notepad.exe,-470' /f | Out-Null
                & reg.exe add 'HKCR\.txt\ShellNew' /v NullFile /t REG_SZ /f | Out-Null
                & reg.exe add 'HKCR\txtfilelegacy' /v FriendlyTypeName /t REG_EXPAND_SZ /d '@C:\Windows\system32\notepad.exe,-469' /f | Out-Null
                & reg.exe add 'HKCR\txtfilelegacy' /ve /t REG_SZ /d 'Text Document' /f | Out-Null
                Write-WfLog 'Bloco de Notas: novo documento de texto restaurado'
                """);
        }

        if (custom.Contains("outlook"))
        {
            sb.AppendLine("""

                Remove-Item -LiteralPath 'Registry::HKLM\Software\Microsoft\WindowsUpdate\Orchestrator\UScheduler_Oobe\OutlookUpdate' -Force -ErrorAction SilentlyContinue
                Write-WfLog 'Outlook: reinstalacao pelo Windows Update removida'
                """);
        }

        if (custom.Contains("devHome"))
        {
            sb.AppendLine("""

                Remove-Item -LiteralPath 'Registry::HKLM\Software\Microsoft\WindowsUpdate\Orchestrator\UScheduler_Oobe\DevHomeUpdate' -Force -ErrorAction SilentlyContinue
                Write-WfLog 'Dev Home: reinstalacao pelo Windows Update removida'
                """);
        }

        // Perfil padrão (novos usuários).
        var defaultUser = new List<string>();
        if (oneDrive)
        {
            defaultUser.Add("& reg.exe delete 'HKU\\WinForgeDefault\\Software\\Microsoft\\Windows\\CurrentVersion\\Run' /v 'OneDriveSetup' /f 2>$null | Out-Null; Write-WfLog 'OneDrive: instalacao automatica removida do perfil padrao'");
        }

        if (custom.Contains("notepadModern"))
        {
            defaultUser.Add("& reg.exe add 'HKU\\WinForgeDefault\\Software\\Microsoft\\Notepad' /v ShowStoreBanner /t REG_DWORD /d 0 /f | Out-Null");
        }

        if (custom.Contains("copilot"))
        {
            defaultUser.Add("& reg.exe add 'HKU\\WinForgeDefault\\Software\\Policies\\Microsoft\\Windows\\WindowsCopilot' /v TurnOffWindowsCopilot /t REG_DWORD /d 1 /f | Out-Null; Write-WfLog 'Copilot: politica TurnOffWindowsCopilot no perfil padrao'");
            // O provedor do Copilot é instalado por usuário: removido no primeiro logon de cada um.
            defaultUser.Add("$runOnce = 'Registry::HKEY_USERS\\WinForgeDefault\\Software\\Microsoft\\Windows\\CurrentVersion\\RunOnce'");
            defaultUser.Add("if (-not (Test-Path -LiteralPath $runOnce)) { New-Item -Path $runOnce -Force | Out-Null }");
            defaultUser.Add("New-ItemProperty -LiteralPath $runOnce -Name 'WinForgeCopilot' -PropertyType String -Force -Value 'powershell.exe -NoProfile -NonInteractive -WindowStyle Hidden -Command \"Get-AppxPackage -Name ''Microsoft.Windows.Ai.Copilot.Provider'' | Remove-AppxPackage\"' | Out-Null");
        }

        if (custom.Contains("internetExplorer"))
        {
            defaultUser.Add("& reg.exe add 'HKU\\WinForgeDefault\\Software\\Microsoft\\Internet Explorer\\LowRegistry\\Audio\\PolicyConfig\\PropertyStore' /f | Out-Null");
        }

        if (defaultUser.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("$hive = Join-Path $env:SystemDrive 'Users\\Default\\NTUSER.DAT'");
            sb.AppendLine("& reg.exe load 'HKU\\WinForgeDefault' $hive | Out-Null");
            sb.AppendLine("try {");
            foreach (var line in defaultUser)
            {
                sb.AppendLine("  " + line);
            }

            sb.AppendLine("} finally {");
            sb.AppendLine("  [GC]::Collect()");
            sb.AppendLine("  [GC]::WaitForPendingFinalizers()");
            sb.AppendLine("  & reg.exe unload 'HKU\\WinForgeDefault' | Out-Null");
            sb.AppendLine("}");
        }

        sb.AppendLine();
        sb.AppendLine("Write-WfLog 'Fim do debloat'");
        return sb.ToString().Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n", "\r\n", StringComparison.Ordinal);
    }

    private static string List(IEnumerable<DebloatTarget> targets, DebloatTargetKind kind) =>
        string.Join(", ", targets.Where(t => t.Kind == kind).Select(static t => Quote(t.Identifier)).Distinct(StringComparer.Ordinal));

    private static string Quote(string value) => "'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";
}
