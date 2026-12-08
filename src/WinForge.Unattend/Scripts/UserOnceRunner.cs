namespace WinForge.Unattend.Scripts;

/// <summary>
/// Primeiro logon de cada usuário em sequência. Cada etapa (personalização, segurança, papel de parede, cores,
/// primeiro logon) grava a sua parte em <c>%ProgramData%\WinForge\UserOnce\NN-nome.ps1</c>; um único RunOnce
/// (<see cref="RunOnceName"/>) chama <c>Run-UserOnce.ps1</c>, que executa as partes uma de cada vez no mesmo console
/// oculto e reinicia o Explorer uma vez no fim (abre de novo se não voltar sozinho). Antes, cada etapa tinha o próprio
/// RunOnce: o Windows rodava todos juntos, abriam várias janelas e mais de um script fechava o Explorer.
/// </summary>
public static class UserOnceRunner
{
    public const string RunOnceName = "WinForgeUserOnce";

    public const string PersonalizationPart = "10-Personalization.ps1";
    public const string SecurityPart = "20-Security.ps1";
    public const string WallpaperPart = "30-Wallpaper.ps1";
    public const string ColorsPart = "40-Colors.ps1";
    public const string FirstLogonPart = "50-FirstLogon.ps1";

    /// <summary>Script do RunOnce (roda no HKCU do usuário, sem elevação).</summary>
    public const string RunnerScript = """
        $ErrorActionPreference = 'Continue'
        $logDir = Join-Path $env:LOCALAPPDATA 'WinForge'
        New-Item -ItemType Directory -Force -Path $logDir | Out-Null
        $log = Join-Path $logDir 'UserOnce.log'
        function Write-WfLog([string]$message) { ('{0:o} {1}' -f (Get-Date), $message) | Add-Content -Path $log -Encoding UTF8 }
        $dir = Join-Path $env:ProgramData 'WinForge\UserOnce'
        $ps = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
        foreach ($f in @(Get-ChildItem -LiteralPath $dir -Filter '*.ps1' -File -ErrorAction SilentlyContinue | Sort-Object Name)) {
          Write-WfLog "Inicio: $($f.Name)"
          # Mesmo console (oculto): uma etapa de cada vez, sem novas janelas.
          & $ps -NoProfile -NonInteractive -ExecutionPolicy Bypass -File $f.FullName
          Write-WfLog "Fim: $($f.Name) (codigo $LASTEXITCODE)"
        }
        # Tema, cores, menu classico e Galeria so aparecem depois que o Explorer reler o registro.
        $session = (Get-Process -Id $PID).SessionId
        function Get-WfExplorer { @(Get-Process -Name explorer -ErrorAction SilentlyContinue | Where-Object { $_.SessionId -eq $session }) }
        Get-WfExplorer | Stop-Process -Force
        for ($i = 0; $i -lt 10 -and (Get-WfExplorer).Count -eq 0; $i++) { Start-Sleep -Seconds 1 }
        if ((Get-WfExplorer).Count -eq 0) {
          Start-Process -FilePath (Join-Path $env:SystemRoot 'explorer.exe')
          Write-WfLog 'Explorer aberto pelo WinForge'
        } else {
          Write-WfLog 'Explorer reiniciado'
        }
        Write-WfLog 'Fim do primeiro logon'
        """;

    /// <summary>
    /// Função PowerShell para os scripts do specialize: <c>Register-WfUserOnce 'HKU-montado' '40-Colors.ps1' $conteudo</c>
    /// grava a parte, o executor e o RunOnce único no perfil padrão (precisa estar carregado em <c>HKU\montado</c>).
    /// </summary>
    public static string RegisterFunction { get; } =
        "$wfUserOnceRunner = @'\r\n" + RunnerScript.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n", "\r\n", StringComparison.Ordinal) + "\r\n'@\r\n"
        + """
        function Register-WfUserOnce([string]$mount, [string]$part, [string]$body) {
          $partDir = Join-Path $env:ProgramData 'WinForge\UserOnce'
          New-Item -ItemType Directory -Force -Path $partDir | Out-Null
          Set-Content -LiteralPath (Join-Path $partDir $part) -Value $body -Encoding UTF8
          $runner = Join-Path $env:ProgramData 'WinForge\Run-UserOnce.ps1'
          Set-Content -LiteralPath $runner -Value $wfUserOnceRunner -Encoding UTF8
          $runOnceKey = "Registry::HKEY_USERS\$mount\Software\Microsoft\Windows\CurrentVersion\RunOnce"
          if (-not (Test-Path -LiteralPath $runOnceKey)) { New-Item -Path $runOnceKey -Force | Out-Null }
          $runCmd = 'powershell.exe -NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy Bypass -File "' + $runner + '"'
          New-ItemProperty -LiteralPath $runOnceKey -Name 'WinForgeUserOnce' -Value $runCmd -PropertyType String -Force | Out-Null
        }
        """.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n", "\r\n", StringComparison.Ordinal);
}
