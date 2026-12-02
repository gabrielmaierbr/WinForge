using System.Text.Json;
using WinForge.Application.Diagnostics;
using WinForge.Core.Diagnostics;
using WinForge.Windows.Processes;

namespace WinForge.Windows.Diagnostics;

/// <summary>
/// Diagnóstico somente leitura (docs/05): um script fixo do PowerShell consulta CIM, cmdlets e registro
/// e devolve JSON com id, estado e valor bruto por item. Nada é alterado; nenhuma chave é lida.
/// </summary>
public static class DiagnosticsCollector
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(90);

    public static async Task<DiagnosticsSnapshot> CollectAsync(CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var powershell = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
        try
        {
            var result = await ProcessRunner.RunAsync(powershell,
                ["-NoLogo", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-Command", Script],
                null, Timeout, cancellationToken).ConfigureAwait(false);
            var json = result.StandardOutput.Trim();
            if (result.ExitCode != 0 || json.Length == 0)
            {
                var message = result.StandardError.Trim();
                return DiagnosticsParser.Failed(ProbeStatus.Error, message.Length > 0 ? message : $"PowerShell terminou com código {result.ExitCode}.", now);
            }

            return DiagnosticsParser.Parse(json, now);
        }
        catch (TimeoutException ex)
        {
            return DiagnosticsParser.Failed(ProbeStatus.Timeout, ex.Message, now);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return DiagnosticsParser.Failed(ProbeStatus.Error, ex.Message, now);
        }
    }

    /// <summary>
    /// Script fixo: não recebe nenhum dado de fora. Cada leitura fica isolada em <c>Probe</c>,
    /// e uma falha vira estado do item (accessDenied, unavailable, error), nunca valor zero.
    /// </summary>
    internal const string Script = """
        $ErrorActionPreference = 'Stop'
        $ProgressPreference = 'SilentlyContinue'
        [Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)
        $items = New-Object System.Collections.Generic.List[object]
        $t = 15

        function Get-Kind($e) {
          $x = $e.Exception
          while ($x -ne $null) {
            if ($x -is [System.UnauthorizedAccessException]) { return 'accessDenied' }
            if ($x -is [System.PlatformNotSupportedException]) { return 'unavailable' }
            if ($x -is [System.Management.Automation.CommandNotFoundException]) { return 'unavailable' }
            if ($x.HResult -eq -2147217405 -or $x.HResult -eq -2147024891) { return 'accessDenied' }
            if ($x.PSObject.Properties['NativeErrorCode'] -and "$($x.NativeErrorCode)" -eq 'AccessDenied') { return 'accessDenied' }
            if ($x.PSObject.Properties['NativeErrorCode'] -and "$($x.NativeErrorCode)" -eq 'InvalidNamespace') { return 'unavailable' }
            $x = $x.InnerException
          }
          return 'error'
        }

        function Probe($id, [scriptblock]$sb) {
          try {
            $v = & $sb
            if ($null -eq $v -or "$v" -eq '') { $items.Add([ordered]@{ id = $id; status = 'unavailable'; value = $null }) }
            else { $items.Add([ordered]@{ id = $id; status = 'available'; value = [string]$v }) }
          } catch {
            $k = Get-Kind $_
            $m = $null
            if ($k -eq 'error') { $m = $_.Exception.Message }
            $items.Add([ordered]@{ id = $id; status = $k; value = $m })
          }
        }

        function Clean($s) { if ($null -eq $s) { return '' }; return ("$s" -replace '[|;\r\n]', ' ').Trim() }

        $os = $null; $cs = $null
        try { $os = Get-CimInstance Win32_OperatingSystem -OperationTimeoutSec $t } catch { }
        try { $cs = Get-CimInstance Win32_ComputerSystem -OperationTimeoutSec $t } catch { }

        Probe 'system.name' { $env:COMPUTERNAME }
        Probe 'system.membership' {
          if ($cs -eq $null) { throw 'Win32_ComputerSystem indisponível.' }
          if ($cs.PartOfDomain) { "domain|$(Clean $cs.Domain)" } else { "workgroup|$(Clean $cs.Workgroup)" }
        }
        Probe 'system.os' { if ($os -eq $null) { throw 'Win32_OperatingSystem indisponível.' }; "$(Clean $os.Caption)|$(Clean $os.OSArchitecture)" }
        Probe 'system.build' {
          $cv = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
          $b = "$($cv.CurrentMajorVersionNumber).$($cv.CurrentMinorVersionNumber).$($cv.CurrentBuildNumber).$($cv.UBR)"
          if ($cv.DisplayVersion) { "$b ($($cv.DisplayVersion))" } else { $b }
        }
        Probe 'system.uptime' { if ($os -eq $null) { throw 'Win32_OperatingSystem indisponível.' }; [int64][math]::Floor(((Get-Date) - $os.LastBootUpTime).TotalMinutes) }

        Probe 'hardware.manufacturer' { Clean $cs.Manufacturer }
        Probe 'hardware.model' { Clean $cs.Model }
        $cpu = $null
        try { $cpu = @(Get-CimInstance Win32_Processor -OperationTimeoutSec $t) } catch { }
        Probe 'hardware.cpu' { if ($cpu -eq $null) { throw 'Win32_Processor indisponível.' }; Clean $cpu[0].Name }
        Probe 'hardware.cores' {
          if ($cpu -eq $null) { throw 'Win32_Processor indisponível.' }
          "$(($cpu | Measure-Object NumberOfCores -Sum).Sum)|$(($cpu | Measure-Object NumberOfLogicalProcessors -Sum).Sum)"
        }
        Probe 'hardware.memory' { if ($cs -eq $null) { throw 'Win32_ComputerSystem indisponível.' }; [int64]$cs.TotalPhysicalMemory }
        Probe 'hardware.board' { $b = Get-CimInstance Win32_BaseBoard -OperationTimeoutSec $t | Select-Object -First 1; (Clean "$($b.Manufacturer) $($b.Product)") }
        Probe 'hardware.firmware' { $b = Get-CimInstance Win32_BIOS -OperationTimeoutSec $t | Select-Object -First 1; (Clean "$($b.Manufacturer) $($b.SMBIOSBIOSVersion)") }

        Probe 'storage.disks' {
          (@(Get-PhysicalDisk | Sort-Object DeviceId | ForEach-Object { "$(Clean $_.FriendlyName)|$($_.MediaType)|$($_.BusType)|$([int64]$_.Size)" }) -join ';')
        }
        Probe 'storage.volumes' {
          (@(Get-Volume | Where-Object { $_.DriveLetter -and $_.DriveType -eq 'Fixed' } | Sort-Object DriveLetter |
            ForEach-Object { "$($_.DriveLetter)|$([int64]$_.SizeRemaining)|$([int64]$_.Size)" }) -join ';')
        }

        $adapters = $null
        try { $adapters = @(Get-NetAdapter -Physical | Sort-Object ifIndex) } catch { }
        Probe 'network.adapters' {
          if ($adapters -eq $null) { throw 'Get-NetAdapter indisponível.' }
          (@($adapters | ForEach-Object { "$(Clean $_.Name)|$(Clean $_.InterfaceDescription)|$($_.Status)|$(Clean $_.LinkSpeed)" }) -join ';')
        }
        Probe 'network.ipv4' {
          (@(Get-NetIPConfiguration | Where-Object { $_.IPv4Address -and $_.NetAdapter.Status -eq 'Up' } | ForEach-Object {
            $ips = @($_.IPv4Address | ForEach-Object { "$($_.IPAddress)/$($_.PrefixLength)" }) -join ','
            $gw = @($_.IPv4DefaultGateway | ForEach-Object { $_.NextHop }) -join ','
            $dns = @($_.DNSServer | Where-Object { $_.AddressFamily -eq 2 } | ForEach-Object { $_.ServerAddresses }) -join ','
            "$(Clean $_.InterfaceAlias)|$ips|$gw|$dns"
          }) -join ';')
        }
        Probe 'network.connectivity' {
          (@(Get-NetConnectionProfile | ForEach-Object { "$(Clean $_.InterfaceAlias)|$($_.IPv4Connectivity)" }) -join ';')
        }
        Probe 'network.mac' {
          if ($adapters -eq $null) { throw 'Get-NetAdapter indisponível.' }
          (@($adapters | ForEach-Object { "$(Clean $_.Name)|$($_.MacAddress)" }) -join ';')
        }

        Probe 'security.tpm' {
          $tpm = Get-Tpm
          # Sem administrador o Get-Tpm devolve campos vazios: não é "sem TPM".
          if ($null -eq $tpm -or $null -eq $tpm.TpmPresent) { throw (New-Object System.UnauthorizedAccessException) }
          $spec = ''
          try { $w = Get-CimInstance -Namespace 'root/cimv2/security/microsofttpm' -ClassName Win32_Tpm -OperationTimeoutSec $t; if ($w) { $spec = ("$($w.SpecVersion)" -split ',')[0].Trim() } } catch { }
          "$($tpm.TpmPresent)|$($tpm.TpmReady)|$spec"
        }
        Probe 'security.secureboot' { if (Confirm-SecureBootUEFI) { 'on' } else { 'off' } }
        Probe 'security.hvci' {
          $dg = Get-CimInstance -Namespace 'root/Microsoft/Windows/DeviceGuard' -ClassName Win32_DeviceGuard -OperationTimeoutSec $t
          if (@($dg.SecurityServicesRunning) -contains 2) { 'on' } else { 'off' }
        }
        Probe 'security.defender' { $mp = Get-MpComputerStatus; "$($mp.AntivirusEnabled)|$($mp.RealTimeProtectionEnabled)" }

        Probe 'licensing.activation' {
          $p = Get-CimInstance SoftwareLicensingProduct -OperationTimeoutSec 30 -Filter "ApplicationID='55c92734-d682-4d71-983e-d6ec3f16059f' AND PartialProductKey IS NOT NULL" | Select-Object -First 1
          if ($p) { "$($p.LicenseStatus)|$(Clean $p.Name)" }
        }

        Probe 'devices.problems' {
          $bad = @(Get-CimInstance Win32_PnPEntity -OperationTimeoutSec $t -Filter 'ConfigManagerErrorCode <> 0')
          $names = @($bad | Select-Object -First 10 | ForEach-Object { Clean $_.Name })
          (@("$($bad.Count)") + $names) -join '|'
        }

        Probe 'reboot.pending' {
          $r = @()
          if (Test-Path 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending') { $r += 'cbs' }
          if (Test-Path 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired') { $r += 'wu' }
          $sm = Get-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Control\Session Manager' -Name PendingFileRenameOperations -ErrorAction SilentlyContinue
          if ($sm -and $sm.PendingFileRenameOperations) { $r += 'pfro' }
          if ($r.Count -eq 0) { 'none' } else { $r -join ',' }
        }

        $bl = [ordered]@{ status = 'available'; volumes = @(); preventDeviceEncryption = $null; policyManaged = $false; message = $null }
        try {
          $bl.volumes = @(Get-BitLockerVolume | Sort-Object MountPoint | ForEach-Object {
            [ordered]@{ mountPoint = "$($_.MountPoint)"; volumeType = "$($_.VolumeType)"; volumeStatus = "$($_.VolumeStatus)";
                        protectionStatus = "$($_.ProtectionStatus)"; encryptionPercentage = [int]$_.EncryptionPercentage; encryptionMethod = "$($_.EncryptionMethod)" }
          })
        } catch {
          $bl.status = Get-Kind $_
          if ($bl.status -eq 'error') { $bl.message = $_.Exception.Message }
        }
        try {
          $k = Get-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Control\BitLocker' -Name PreventDeviceEncryption -ErrorAction SilentlyContinue
          if ($k) { $bl.preventDeviceEncryption = [int]$k.PreventDeviceEncryption }
        } catch { }
        $bl.policyManaged = Test-Path 'HKLM:\SOFTWARE\Policies\Microsoft\FVE'

        [ordered]@{ items = $items.ToArray(); bitlocker = $bl } | ConvertTo-Json -Depth 6 -Compress
        """;
}
