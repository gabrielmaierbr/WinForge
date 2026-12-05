namespace WinForge.Unattend.Features.Handlers;

/// <summary>
/// .NET Framework 3.5 no specialize, instalado da própria mídia (<c>sources\sxs</c>) com DISM, sem internet.
/// Script fixo, ASCII, com log em <c>%ProgramData%\WinForge\Logs\NetFx3.log</c>.
/// </summary>
public sealed class NetFx3FeatureHandler : IFeatureHandler
{
    public const string CommandDescription = "WinForge: .NET Framework 3.5";

    public const string Script = @"Scripts\NetFx3.ps1";

    public string Id => "netfx3";

    public void Apply(FeatureCompilationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!context.Project.Applications.InstallNetFx3)
        {
            SpecializeCommands.Remove(context, CommandDescription);
            return;
        }

        context.AddAsset(new GeneratedAsset(Script, BuildScript()));
        SpecializeCommands.Upsert(context, CommandDescription, SpecializeCommands.PowerShellFile(Script));
    }

    public static string BuildScript() => """
        # Gerado pelo WinForge (.NET Framework 3.5). Nao editar.
        $ErrorActionPreference = 'Continue'
        $logDir = Join-Path $env:ProgramData 'WinForge\Logs'
        New-Item -ItemType Directory -Force -Path $logDir | Out-Null
        $log = Join-Path $logDir 'NetFx3.log'
        function Write-WfLog([string]$message) { ('{0:o} {1}' -f (Get-Date), $message) | Add-Content -Path $log -Encoding UTF8 }

        # ISO do WinForge: sources\sxs ja veio para o disco junto com o $OEM$ (antes do 1o reinicio).
        # XML avulso: procura a midia, que precisa estar conectada (com Ventoy ela some depois do 1o reinicio).
        $source = $null
        $local = Join-Path $env:SystemDrive 'WinForgeDeployment\sxs'
        if (Get-ChildItem -LiteralPath $local -Filter '*netfx3*.cab' -ErrorAction SilentlyContinue | Select-Object -First 1) { $source = $local }
        if (-not $source) { foreach ($drive in Get-PSDrive -PSProvider FileSystem) {
          $sxs = Join-Path $drive.Root 'sources\sxs'
          if (Get-ChildItem -LiteralPath $sxs -Filter '*netfx3*.cab' -ErrorAction SilentlyContinue | Select-Object -First 1) { $source = $sxs; break }
        } }

        if (-not $source) {
          Write-WfLog 'sources\sxs nao encontrado no disco nem na midia: .NET Framework 3.5 nao instalado'
        } else {
          Write-WfLog "Instalando .NET Framework 3.5 de $source"
          $dism = Join-Path $env:SystemRoot 'System32\dism.exe'
          & $dism /Online /Enable-Feature /FeatureName:NetFx3 /All /LimitAccess "/Source:$source" /NoRestart | Out-Null
          Write-WfLog ("DISM terminou com codigo {0}" -f $LASTEXITCODE)
        }
        """.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n", "\r\n", StringComparison.Ordinal);
}
