using System.Globalization;
using System.Text;
using WinForge.Unattend.Personalization;

namespace WinForge.Unattend.Scripts;

/// <summary>
/// Script do specialize que grava valores de registro planejados (perfil padrão carregado
/// temporariamente, HKLM, tela de logon) e passos fixos. ASCII; log por valor.
/// Valores <see cref="RegistryHive.CurrentUser"/> vão para um script por usuário em
/// <c>%ProgramData%\WinForge\UserOnce</c>, chamado pelo RunOnce do perfil padrão no primeiro logon de cada
/// usuário (HKCU dele, log em <c>%LOCALAPPDATA%\WinForge</c>), que reinicia o Explorer no fim.
/// </summary>
public static class RegistryScriptBuilder
{
    public static string Build(string title, string logFileName, IReadOnlyList<RegistryEdit> edits, IReadOnlyCollection<ScriptStep> steps)
    {
        ArgumentNullException.ThrowIfNull(edits);
        ArgumentNullException.ThrowIfNull(steps);
        var sb = new StringBuilder();
        sb.AppendLine(CultureInfo.InvariantCulture, $"# Gerado pelo WinForge ({title}). Nao editar. Gravar na midia em UTF-8 com BOM.");
        sb.AppendLine("$ErrorActionPreference = 'Continue'");
        sb.AppendLine("$logDir = Join-Path $env:ProgramData 'WinForge\\Logs'");
        sb.AppendLine("New-Item -ItemType Directory -Force -Path $logDir | Out-Null");
        sb.AppendLine(CultureInfo.InvariantCulture, $"$log = Join-Path $logDir {Q(logFileName)}");
        sb.AppendLine("function Write-WfLog([string]$message) { ('{0:o} {1}' -f (Get-Date), $message) | Add-Content -Path $log -Encoding UTF8 }");
        sb.AppendLine();
        var userEdits = edits.Where(static e => e.Hive == RegistryHive.CurrentUser).ToList();
        if (userEdits.Count > 0)
        {
            var name = UserOnceName(logFileName);
            sb.AppendLine("$userDir = Join-Path $env:ProgramData 'WinForge\\UserOnce'");
            sb.AppendLine("New-Item -ItemType Directory -Force -Path $userDir | Out-Null");
            sb.AppendLine(CultureInfo.InvariantCulture, $"$userScript = Join-Path $userDir {Q(name + ".ps1")}");
            sb.AppendLine(CultureInfo.InvariantCulture, $"$userRunOnceName = {Q(name)}");
            sb.AppendLine("$userBody = @'");
            sb.AppendLine(BuildUserScript(name, userEdits));
            sb.AppendLine("'@");
            sb.AppendLine("Set-Content -LiteralPath $userScript -Value $userBody -Encoding UTF8");
            sb.AppendLine("Write-WfLog \"Script por usuario gravado: $userScript\"");
            sb.AppendLine();
        }

        sb.AppendLine("$edits = @(");
        foreach (var e in edits.Where(static e => e.Hive != RegistryHive.CurrentUser))
        {
            sb.AppendLine(CultureInfo.InvariantCulture, $"  @{{ Id = {Q(e.SettingId)}; Hive = {Q(e.Hive.ToString())}; Key = {Q(e.Key)}; Name = {Q(e.Name)}; Kind = {Q(e.Kind.ToString())}; Value = {Q(e.Value)} }}");
        }

        sb.AppendLine(")");
        sb.AppendLine("""
            $roots = @{
              DefaultUser = 'Registry::HKEY_USERS\WinForgeDefault'
              Machine     = 'Registry::HKEY_LOCAL_MACHINE'
              LogonScreen = 'Registry::HKEY_USERS\.DEFAULT'
            }

            $needsDefault = (@($edits | Where-Object { $_.Hive -eq 'DefaultUser' }).Count -gt 0) -or (Test-Path variable:userScript)
            if ($needsDefault) {
              $hive = Join-Path $env:SystemDrive 'Users\Default\NTUSER.DAT'
              & reg.exe load 'HKU\WinForgeDefault' $hive | Out-Null
              if ($LASTEXITCODE -ne 0) { Write-WfLog "Falha ao carregar o perfil padrao: $hive" }
            }

            try {
              foreach ($e in $edits) {
                $path = Join-Path $roots[$e.Hive] $e.Key
                try {
                  if (-not (Test-Path -LiteralPath $path)) { New-Item -Path $path -Force | Out-Null }
                  if ($e.Name -eq '' -and $e.Kind -eq 'DWord') {
                    New-ItemProperty -LiteralPath $path -Name '(default)' -Value ([int]$e.Value) -PropertyType DWord -Force | Out-Null
                  } elseif ($e.Name -eq '') {
                    Set-Item -LiteralPath $path -Value $e.Value
                  } else {
                    $type = switch ($e.Kind) { 'DWord' { 'DWord' } 'ExpandText' { 'ExpandString' } default { 'String' } }
                    $value = if ($e.Kind -eq 'DWord') { [int]$e.Value } else { [string]$e.Value }
                    New-ItemProperty -LiteralPath $path -Name $e.Name -Value $value -PropertyType $type -Force | Out-Null
                  }
                  Write-WfLog ("OK {0}: {1}\{2}\{3} = {4}" -f $e.Id, $e.Hive, $e.Key, $e.Name, $e.Value)
                } catch {
                  Write-WfLog ("FALHA {0}: {1}\{2}\{3} - {4}" -f $e.Id, $e.Hive, $e.Key, $e.Name, $_.Exception.Message)
                }
              }
              if (Test-Path variable:userScript) {
                # RunOnce no perfil padrao: roda uma vez no primeiro logon de cada novo usuario.
                $runOnce = 'Registry::HKEY_USERS\WinForgeDefault\Software\Microsoft\Windows\CurrentVersion\RunOnce'
                if (-not (Test-Path -LiteralPath $runOnce)) { New-Item -Path $runOnce -Force | Out-Null }
                $cmd = 'powershell.exe -NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy Bypass -File "' + $userScript + '"'
                New-ItemProperty -LiteralPath $runOnce -Name $userRunOnceName -Value $cmd -PropertyType String -Force | Out-Null
                Write-WfLog "RunOnce do perfil padrao: $userRunOnceName"
              }
            } finally {
              if ($needsDefault) {
                [GC]::Collect()
                [GC]::WaitForPendingFinalizers()
                & reg.exe unload 'HKU\WinForgeDefault' | Out-Null
              }
            }
            """);

        if (steps.Contains(ScriptStep.RemoveEdgeDesktopShortcut))
        {
            sb.AppendLine("""

                $lnk = Join-Path $env:PUBLIC 'Desktop\Microsoft Edge.lnk'
                if (Test-Path -LiteralPath $lnk) { Remove-Item -LiteralPath $lnk -Force; Write-WfLog 'Atalho do Edge removido da area de trabalho publica' }
                """);
        }

        if (steps.Contains(ScriptStep.EnableRemoteDesktopFirewallRules))
        {
            sb.AppendLine("""

                # Grupo "Area de Trabalho Remota" pelo identificador neutro (independe do idioma).
                try { Enable-NetFirewallRule -Group '@FirewallAPI.dll,-28752' -ErrorAction Stop; Write-WfLog 'Firewall: regras de Area de Trabalho Remota ativadas' }
                catch { Write-WfLog "Firewall: falha ao ativar regras de RDP - $($_.Exception.Message)" }
                """);
        }

        AppendExtraSteps(sb, steps);
        sb.AppendLine();
        sb.AppendLine(CultureInfo.InvariantCulture, $"Write-WfLog {Q("Fim: " + title)}");
        return sb.ToString().Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n", "\r\n", StringComparison.Ordinal);
    }

    private static void AppendExtraSteps(StringBuilder sb, IReadOnlyCollection<ScriptStep> steps)
    {
        if (steps.Contains(ScriptStep.PasswordsNeverExpire))
        {
            sb.AppendLine("""

                & (Join-Path $env:SystemRoot 'System32\net.exe') accounts '/maxpwage:UNLIMITED' | Out-Null
                Write-WfLog ("Senhas sem validade: codigo {0}" -f $LASTEXITCODE)
                """);
        }

        if (steps.Contains(ScriptStep.DisableTelemetryServices))
        {
            sb.AppendLine("""

                foreach ($svc in @('DiagTrack', 'dmwappushservice')) {
                  try { Stop-Service -Name $svc -Force -ErrorAction SilentlyContinue; Set-Service -Name $svc -StartupType Disabled -ErrorAction Stop; Write-WfLog "Servico desativado: $svc" }
                  catch { Write-WfLog "Servico $svc - $($_.Exception.Message)" }
                }
                $tasks = @(
                  @('\Microsoft\Windows\Application Experience\', 'Microsoft Compatibility Appraiser'),
                  @('\Microsoft\Windows\Application Experience\', 'ProgramDataUpdater'),
                  @('\Microsoft\Windows\Autochk\', 'Proxy'),
                  @('\Microsoft\Windows\Customer Experience Improvement Program\', 'Consolidator'),
                  @('\Microsoft\Windows\Customer Experience Improvement Program\', 'UsbCeip'),
                  @('\Microsoft\Windows\DiskDiagnostic\', 'Microsoft-Windows-DiskDiagnosticDataCollector'),
                  @('\Microsoft\Windows\Feedback\Siuf\', 'DmClient'),
                  @('\Microsoft\Windows\Feedback\Siuf\', 'DmClientOnScenarioDownload')
                )
                foreach ($t in $tasks) {
                  try { Disable-ScheduledTask -TaskPath $t[0] -TaskName $t[1] -ErrorAction Stop | Out-Null; Write-WfLog "Tarefa desativada: $($t[0])$($t[1])" }
                  catch { Write-WfLog "Tarefa ausente: $($t[0])$($t[1])" }
                }
                """);
        }

        if (steps.Contains(ScriptStep.SysMainEnable) || steps.Contains(ScriptStep.SysMainDisable) || steps.Contains(ScriptStep.SysMainByDiskType))
        {
            var mode = steps.Contains(ScriptStep.SysMainEnable) ? "on" : steps.Contains(ScriptStep.SysMainDisable) ? "off" : "auto";
            sb.AppendLine(CultureInfo.InvariantCulture, $"\r\n$sysMain = '{mode}'");
            sb.AppendLine("""
                if ($sysMain -eq 'auto') {
                  $media = @(Get-PhysicalDisk -ErrorAction SilentlyContinue | ForEach-Object { "$($_.MediaType)" })
                  if ($media -contains 'HDD') { $sysMain = 'on' }
                  elseif ($media.Count -gt 0 -and @($media | Where-Object { $_ -ne 'SSD' }).Count -eq 0) { $sysMain = 'off' }
                  else { $sysMain = 'keep'; Write-WfLog "SysMain: tipo de disco desconhecido ($($media -join ', ')), mantido" }
                }
                try {
                  if ($sysMain -eq 'on') { Set-Service -Name SysMain -StartupType Automatic -ErrorAction Stop; Write-WfLog 'SysMain ligado' }
                  elseif ($sysMain -eq 'off') { Stop-Service -Name SysMain -Force -ErrorAction SilentlyContinue; Set-Service -Name SysMain -StartupType Disabled -ErrorAction Stop; Write-WfLog 'SysMain desligado' }
                } catch { Write-WfLog "SysMain - $($_.Exception.Message)" }
                """);
        }

        if (steps.Contains(ScriptStep.DisableAiTasks))
        {
            sb.AppendLine("""

                $aiTasks = @(Get-ScheduledTask -ErrorAction SilentlyContinue | Where-Object { $_.TaskPath -like '\Microsoft\Windows\WindowsAI\*' })
                foreach ($task in $aiTasks) {
                  try { $task | Disable-ScheduledTask -ErrorAction Stop | Out-Null; Write-WfLog "Tarefa de IA desativada: $($task.TaskPath)$($task.TaskName)" }
                  catch { Write-WfLog "Tarefa de IA $($task.TaskName) - $($_.Exception.Message)" }
                }
                if ($aiTasks.Count -eq 0) { Write-WfLog 'Nenhuma tarefa de IA encontrada' }
                """);
        }
    }

    /// <summary>Nome do script/RunOnce por usuário a partir do log (ex.: "Personalization.log" → "WinForgePersonalization").</summary>
    public static string UserOnceName(string logFileName) =>
        "WinForge" + string.Concat(Path.GetFileNameWithoutExtension(logFileName).Where(char.IsAsciiLetterOrDigit));

    /// <summary>Script do primeiro logon (HKCU do próprio usuário). Valor padrão vazio pelo reg.exe, como o unattend-generator.</summary>
    public static string BuildUserScript(string name, IReadOnlyList<RegistryEdit> edits)
    {
        ArgumentNullException.ThrowIfNull(edits);
        var sb = new StringBuilder();
        sb.AppendLine("$ErrorActionPreference = 'Continue'");
        sb.AppendLine("$logDir = Join-Path $env:LOCALAPPDATA 'WinForge'");
        sb.AppendLine("New-Item -ItemType Directory -Force -Path $logDir | Out-Null");
        sb.AppendLine(CultureInfo.InvariantCulture, $"$log = Join-Path $logDir {Q(name + ".log")}");
        sb.AppendLine("function Write-WfLog([string]$message) { ('{0:o} {1}' -f (Get-Date), $message) | Add-Content -Path $log -Encoding UTF8 }");
        sb.AppendLine("$edits = @(");
        foreach (var e in edits)
        {
            sb.AppendLine(CultureInfo.InvariantCulture, $"  @{{ Id = {Q(e.SettingId)}; Key = {Q(e.Key)}; Name = {Q(e.Name)}; Kind = {Q(e.Kind.ToString())}; Value = {Q(e.Value)} }}");
        }

        sb.AppendLine(")");
        sb.Append("""
            foreach ($e in $edits) {
              try {
                if ($e.Name -eq '' -and $e.Kind -ne 'DWord') {
                  & reg.exe add ('HKCU\' + $e.Key) /ve /d $e.Value /f | Out-Null
                  if ($LASTEXITCODE -ne 0) { throw "reg.exe codigo $LASTEXITCODE" }
                } else {
                  $path = Join-Path 'Registry::HKEY_CURRENT_USER' $e.Key
                  if (-not (Test-Path -LiteralPath $path)) { New-Item -Path $path -Force | Out-Null }
                  $type = switch ($e.Kind) { 'DWord' { 'DWord' } 'ExpandText' { 'ExpandString' } default { 'String' } }
                  $value = if ($e.Kind -eq 'DWord') { [int]$e.Value } else { [string]$e.Value }
                  $valueName = if ($e.Name -eq '') { '(default)' } else { $e.Name }
                  New-ItemProperty -LiteralPath $path -Name $valueName -Value $value -PropertyType $type -Force | Out-Null
                }
                Write-WfLog ("OK {0}: HKCU\{1}\{2} = {3}" -f $e.Id, $e.Key, $e.Name, $e.Value)
              } catch {
                Write-WfLog ("FALHA {0}: HKCU\{1}\{2} - {3}" -f $e.Id, $e.Key, $e.Name, $_.Exception.Message)
              }
            }
            # Tema, menu classico e galeria so aparecem depois que o Explorer reler o registro (ele reabre sozinho).
            Get-Process -Name explorer -ErrorAction SilentlyContinue | Where-Object { $_.SessionId -eq (Get-Process -Id $PID).SessionId } | Stop-Process -Force
            Write-WfLog 'Explorer reiniciado'
            """);
        return sb.ToString().Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd();
    }

    private static string Q(string value) => "'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";
}
