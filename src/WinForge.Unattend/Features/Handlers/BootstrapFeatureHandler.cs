namespace WinForge.Unattend.Features.Handlers;

/// <summary>
/// Quando há aplicativos na fila ou backup de drivers: <c>Scripts\Bootstrap.ps1</c> no specialize protege a pasta
/// da implantação (ACL por SID) e registra a tarefa de logon que abre o Setup Center
/// (administradores, privilégio elevado, sessão interativa). Sem autologon, sem sessão 0.
/// </summary>
public sealed class BootstrapFeatureHandler : IFeatureHandler
{
    public const string CommandDescription = "WinForge: bootstrap";

    public const string Script = @"Scripts\Bootstrap.ps1";

    public const string TaskPath = @"\WinForge\";

    public const string TaskName = "WinForge Setup Center";

    public string Id => "bootstrap";

    public void Apply(FeatureCompilationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!context.Project.NeedsSetupCenter)
        {
            SpecializeCommands.Remove(context, CommandDescription);
            return;
        }

        context.AddAsset(new GeneratedAsset(Script, BuildScript()));
        SpecializeCommands.Upsert(context, CommandDescription, SpecializeCommands.PowerShellFile(Script));
    }

    public static string BuildScript() => """
        # Gerado pelo WinForge (bootstrap). Nao editar. Gravar na midia em UTF-8 com BOM.
        $ErrorActionPreference = 'Continue'
        $logDir = Join-Path $env:ProgramData 'WinForge\Logs'
        New-Item -ItemType Directory -Force -Path $logDir | Out-Null
        $log = Join-Path $logDir 'Bootstrap.log'
        function Write-WfLog([string]$message) { ('{0:o} {1}' -f (Get-Date), $message) | Add-Content -Path $log -Encoding UTF8 }

        $root = Join-Path $env:SystemDrive 'WinForgeDeployment'
        $exe = Join-Path $root 'Runtime\WinForge.SetupCenter.exe'
        if (-not (Test-Path -LiteralPath $exe)) { Write-WfLog "Setup Center ausente: $exe"; exit 0 }

        # Somente SYSTEM e Administradores escrevem; Usuarios apenas leem (SIDs, independe do idioma).
        & icacls.exe $root /inheritance:r /grant:r '*S-1-5-18:(OI)(CI)F' '*S-1-5-32-544:(OI)(CI)F' '*S-1-5-32-545:(OI)(CI)RX' /T /C /Q | Out-Null
        Write-WfLog "ACL aplicada em $root (codigo $LASTEXITCODE)"

        try {
          $action = New-ScheduledTaskAction -Execute $exe -WorkingDirectory (Split-Path $exe)
          $trigger = New-ScheduledTaskTrigger -AtLogOn
          $trigger.Delay = 'PT30S'
          $principal = New-ScheduledTaskPrincipal -GroupId 'S-1-5-32-544' -RunLevel Highest
          $settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit (New-TimeSpan -Seconds 0) -MultipleInstances IgnoreNew
          Register-ScheduledTask -TaskPath '\WinForge\' -TaskName 'WinForge Setup Center' -Action $action -Trigger $trigger -Principal $principal -Settings $settings -Force | Out-Null
          Write-WfLog 'Tarefa de logon registrada: \WinForge\WinForge Setup Center'
        } catch {
          Write-WfLog "Falha ao registrar a tarefa de logon - $($_.Exception.Message)"
        }
        """.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n", "\r\n", StringComparison.Ordinal);
}
