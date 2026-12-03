using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using WinForge.Core.Media;
using WinForge.Windows.Processes;

namespace WinForge.Windows.Iso;

/// <summary>
/// Cria um pendrive de instalação a partir da ISO gerada: MBR, partição ativa FAT32 (UEFI e BIOS),
/// cópia dos arquivos, install.wim maior que 4 GB dividido em install.swm (dism /Split-Image) e
/// código de boot (bootsect da própria ISO). Apaga tudo no pendrive: só depois da confirmação do usuário.
/// </summary>
public static class UsbMediaWriter
{
    /// <summary>Discos USB (sem o disco do sistema), somente leitura e sem elevação.</summary>
    public static async Task<IReadOnlyList<UsbDisk>> ListAsync(CancellationToken cancellationToken)
    {
        var r = await ProcessRunner.RunAsync(Drivers.PowerShell.Path,
            ["-NoLogo", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-Command", ListScript],
            null, TimeSpan.FromSeconds(60), cancellationToken).ConfigureAwait(false);
        if (r.ExitCode != 0)
        {
            throw new InvalidOperationException("Não foi possível listar os pendrives: " + r.StandardError.Trim());
        }

        return UsbMedia.ParseDisks(r.StandardOutput);
    }

    /// <summary>
    /// Grava a ISO no disco. O script elevado confere de novo que o disco é USB, não é do sistema e tem o
    /// mesmo tamanho da lista (evita apagar outro disco conectado no meio). Não dá para cancelar depois de
    /// iniciado. Devolve um aviso opcional (ex.: só inicia em UEFI).
    /// </summary>
    public static async Task<string?> WriteAsync(UsbDisk disk, string isoPath, IProgress<UsbWriteProgress>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(disk);
        ArgumentException.ThrowIfNullOrWhiteSpace(isoPath);
        var isoBytes = new FileInfo(isoPath).Length;
        if (UsbMedia.Problem(disk, isoBytes, isoPath) is { } problem)
        {
            throw new InvalidOperationException(problem);
        }

        var work = Path.Combine(Path.GetTempPath(), "WinForge-usb-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(work);
        var statusPath = Path.Combine(work, "status.json");
        try
        {
            var script = WriteScript
                .Replace("__DISK__", disk.Number.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
                .Replace("__SIZE__", disk.SizeBytes.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
                .Replace("__MAXPART__", UsbMedia.MaxFat32PartitionBytes.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
                .Replace("__PART_MB__", UsbMedia.SplitPartMegabytes.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
                .Replace("__ISO__", B64(Path.GetFullPath(isoPath)), StringComparison.Ordinal)
                .Replace("__STATUS__", B64(statusPath), StringComparison.Ordinal);
            var info = new ProcessStartInfo(Drivers.PowerShell.Path)
            {
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden,
            };
            foreach (var arg in new[] { "-NoLogo", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-EncodedCommand",
                         Convert.ToBase64String(Encoding.Unicode.GetBytes(script)) })
            {
                info.ArgumentList.Add(arg);
            }

            Process? process;
            try
            {
                process = Process.Start(info);
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
            {
                throw new OperationCanceledException("A permissão de administrador foi recusada.", ex);
            }

            using (process)
            {
                if (process is null)
                {
                    throw new InvalidOperationException("Não foi possível iniciar a gravação.");
                }

                var deadline = DateTime.UtcNow.AddHours(3);
                while (!process.HasExited)
                {
                    if (DateTime.UtcNow > deadline)
                    {
                        throw new TimeoutException("A gravação passou de 3 horas sem terminar.");
                    }

                    Report(statusPath, isoBytes, progress);
                    await Task.Delay(700, cancellationToken).ConfigureAwait(false);
                }
            }

            var final = Read(statusPath) ?? throw new InvalidOperationException("A gravação terminou sem resultado.");
            if (!final.Finished || !final.Succeeded)
            {
                throw new InvalidOperationException(final.Message ?? "A gravação não terminou.");
            }

            progress?.Report(new UsbWriteProgress(UsbWriteStage.Done, 100));
            return final.Message;
        }
        finally
        {
            try
            {
                Directory.Delete(work, recursive: true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }

    /// <summary>Copiando e dividindo: mede o espaço usado no pendrive em relação ao tamanho da ISO.</summary>
    private static void Report(string statusPath, long isoBytes, IProgress<UsbWriteProgress>? progress)
    {
        if (progress is null || Read(statusPath) is not { } status)
        {
            return;
        }

        double? percent = null;
        if (status.Stage is UsbWriteStage.Copying or UsbWriteStage.Splitting && status.Letter is { } letter && isoBytes > 0)
        {
            try
            {
                var drive = new DriveInfo(letter);
                if (drive.IsReady)
                {
                    percent = Math.Clamp((drive.TotalSize - drive.TotalFreeSpace) * 100d / isoBytes, 0, 99);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
            }
        }

        progress.Report(new UsbWriteProgress(status.Stage, percent));
    }

    private static UsbWriteStatus? Read(string statusPath)
    {
        try
        {
            if (!File.Exists(statusPath))
            {
                return null;
            }

            using var stream = new FileStream(statusPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream, Encoding.UTF8);
            return UsbMedia.ParseStatus(reader.ReadToEnd());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string B64(string text) => Convert.ToBase64String(Encoding.UTF8.GetBytes(text));

    private const string ListScript = """
        $ErrorActionPreference = 'Stop'
        [Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)
        $list = @(Get-CimInstance Win32_DiskDrive -Filter "InterfaceType='USB'" -OperationTimeoutSec 30 | ForEach-Object {
          $d = $_
          $letters = @(Get-CimAssociatedInstance -InputObject $d -ResultClassName Win32_DiskPartition | ForEach-Object {
            Get-CimAssociatedInstance -InputObject $_ -ResultClassName Win32_LogicalDisk } | ForEach-Object { "$($_.DeviceID)" })
          if ($letters -notcontains $env:SystemDrive) {
            [ordered]@{ number = [int]$d.Index; name = "$($d.Model)"; size = [long]$d.Size; letters = $letters }
          }
        })
        ConvertTo-Json -InputObject $list -Depth 3 -Compress
        """;

    private const string WriteScript = """
        $ErrorActionPreference = 'Stop'
        $diskNumber = __DISK__
        $expectedSize = [long]__SIZE__
        $maxPart = [long]__MAXPART__
        $iso = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('__ISO__'))
        $statusPath = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('__STATUS__'))
        $script:stage = 'preparing'
        $script:letter = $null
        function Write-UsbStatus($stage, $finished, $ok, $message) {
          $script:stage = $stage
          $o = [ordered]@{ stage = $stage; letter = $script:letter; finished = [bool]$finished; ok = [bool]$ok; message = $message }
          $tmp = $statusPath + '.tmp'
          [IO.File]::WriteAllText($tmp, (ConvertTo-Json -InputObject $o -Compress), (New-Object System.Text.UTF8Encoding($false)))
          Move-Item -LiteralPath $tmp -Destination $statusPath -Force
        }
        $mounted = $false
        $note = $null
        try {
          Write-UsbStatus 'preparing' $false $false $null
          $dd = Get-CimInstance Win32_DiskDrive -Filter "Index=$diskNumber"
          if ($null -eq $dd -or $dd.InterfaceType -ne 'USB' -or [long]$dd.Size -ne $expectedSize) { throw 'O pendrive mudou desde a escolha. Escolha de novo.' }
          $disk = Get-Disk -Number $diskNumber
          if ($disk.IsBoot -or $disk.IsSystem) { throw 'O disco escolhido contém o sistema.' }
          $isoRoot = [IO.Path]::GetPathRoot($iso).TrimEnd('\')
          $usbLetters = @(Get-Partition -DiskNumber $diskNumber -ErrorAction SilentlyContinue | Where-Object { $_.DriveLetter } | ForEach-Object { "$($_.DriveLetter):" })
          if ($usbLetters -contains $isoRoot) { throw 'A ISO está neste pendrive. Copie-a para outro disco antes.' }

          $image = Mount-DiskImage -ImagePath $iso -Access ReadOnly -StorageType ISO -PassThru
          $mounted = $true
          $src = $null
          for ($i = 0; $i -lt 20 -and -not $src; $i++) {
            $l = ($image | Get-Volume -ErrorAction SilentlyContinue).DriveLetter
            if ($l) { $src = "$($l):\" } else { Start-Sleep -Milliseconds 500 }
          }
          if (-not $src) { throw 'Não foi possível abrir a ISO.' }
          $wim = Join-Path $src 'sources\install.wim'
          $big = @(Get-ChildItem -LiteralPath $src -Recurse -File | Where-Object { $_.Length -gt 4294967295 -and $_.FullName -ne $wim })
          if ($big.Count -gt 0) { throw "A ISO tem um arquivo maior que 4 GB que não pode ser dividido: $($big[0].Name)" }

          Write-UsbStatus 'formatting' $false $false $null
          if ($disk.PartitionStyle -ne 'RAW') { Clear-Disk -Number $diskNumber -RemoveData -RemoveOEM -Confirm:$false }
          $disk = Get-Disk -Number $diskNumber
          if ($disk.PartitionStyle -eq 'RAW') { Initialize-Disk -Number $diskNumber -PartitionStyle MBR }
          elseif ($disk.PartitionStyle -ne 'MBR') { Set-Disk -Number $diskNumber -PartitionStyle MBR }
          if ([long]$disk.Size -gt $maxPart) { $part = New-Partition -DiskNumber $diskNumber -Size $maxPart -IsActive }
          else { $part = New-Partition -DiskNumber $diskNumber -UseMaximumSize -IsActive }
          Format-Volume -Partition $part -FileSystem FAT32 -NewFileSystemLabel 'WINFORGE' -Confirm:$false -Force | Out-Null
          $part = Get-Partition -DiskNumber $diskNumber -PartitionNumber $part.PartitionNumber
          if (-not $part.DriveLetter) {
            Add-PartitionAccessPath -DiskNumber $diskNumber -PartitionNumber $part.PartitionNumber -AssignDriveLetter
            $part = Get-Partition -DiskNumber $diskNumber -PartitionNumber $part.PartitionNumber
          }
          if (-not $part.DriveLetter) { throw 'O pendrive foi formatado, mas ficou sem letra de unidade.' }
          $script:letter = "$($part.DriveLetter):"
          $dst = "$($part.DriveLetter):\"

          Write-UsbStatus 'copying' $false $false $null
          $robocopy = Join-Path $env:SystemRoot 'System32\robocopy.exe'
          & $robocopy $src $dst /E /XF install.wim /R:1 /W:1 /NFL /NDL /NJH /NJS /NP | Out-Null
          if ($LASTEXITCODE -ge 8) { throw "Falha ao copiar os arquivos (robocopy $LASTEXITCODE)." }
          if (Test-Path -LiteralPath $wim) {
            if ((Get-Item -LiteralPath $wim).Length -gt 4294967295) {
              Write-UsbStatus 'splitting' $false $false $null
              $dism = Join-Path $env:SystemRoot 'System32\dism.exe'
              & $dism /English /Split-Image "/ImageFile:$wim" ('/SWMFile:' + (Join-Path $dst 'sources\install.swm')) /FileSize:__PART_MB__ | Out-Null
              if ($LASTEXITCODE -ne 0) { throw "Falha ao dividir install.wim (dism $LASTEXITCODE)." }
            } else {
              Copy-Item -LiteralPath $wim -Destination (Join-Path $dst 'sources\install.wim')
            }
          }

          Write-UsbStatus 'makingbootable' $false $false $null
          $bootsect = Join-Path $src 'boot\bootsect.exe'
          $bootOk = $false
          if (Test-Path -LiteralPath $bootsect) {
            try { & $bootsect /nt60 $script:letter /force /mbr | Out-Null; $bootOk = ($LASTEXITCODE -eq 0) } catch { $bootOk = $false }
          }
          if (-not $bootOk) { $note = 'O pendrive inicia em UEFI; o código de boot para BIOS antigo não foi gravado' }
          Write-UsbStatus 'done' $true $true $note
        } catch {
          Write-UsbStatus $script:stage $true $false $_.Exception.Message
        } finally {
          if ($mounted) { Dismount-DiskImage -ImagePath $iso -ErrorAction SilentlyContinue | Out-Null }
        }
        """;
}
