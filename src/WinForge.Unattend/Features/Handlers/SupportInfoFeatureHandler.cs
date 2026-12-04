using System.Globalization;
using System.Text;
using WinForge.Core.Personalization;
using WinForge.Core.Validation;

namespace WinForge.Unattend.Features.Handlers;

/// <summary>
/// Informações OEM: no specialize, <c>Scripts\SupportInfo.ps1</c> grava
/// <c>HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\OEMInformation</c> (Manufacturer, SupportPhone, SupportHours,
/// SupportURL). Os textos entram só como literais com aspas simples.
/// </summary>
public sealed class SupportInfoFeatureHandler : IFeatureHandler
{
    public const string CommandDescription = "WinForge: informações OEM";

    public const string Script = @"Scripts\SupportInfo.ps1";

    public string Id => "support";

    public void Apply(FeatureCompilationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var s = context.Project.Support;
        if (!s.Apply)
        {
            SpecializeCommands.Remove(context, CommandDescription);
            return;
        }

        var problems = SupportInfoRules.Validate(s);
        if (problems.Count > 0)
        {
            foreach (var problem in problems)
            {
                context.Report(new ValidationIssue("support.invalid", "personalization", problem + " (Personalização › Informações OEM)", ValidationSeverity.Error));
            }

            SpecializeCommands.Remove(context, CommandDescription);
            return;
        }

        context.AddAsset(new GeneratedAsset(Script, BuildScript(s)));
        SpecializeCommands.Upsert(context, CommandDescription, SpecializeCommands.PowerShellFile(Script));
        context.Report(new ValidationIssue("support.where", "personalization",
            "As informações OEM aparecem em Configurações › Sistema › Sobre.",
            ValidationSeverity.Info));
    }

    public static string BuildScript(SupportInfoSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var sb = new StringBuilder();
        sb.AppendLine("# Gerado pelo WinForge (informacoes OEM). Nao editar. Gravar na midia em UTF-8 com BOM.");
        sb.AppendLine("$ErrorActionPreference = 'Continue'");
        sb.AppendLine(CultureInfo.InvariantCulture, $"$values = [ordered]@{{ Manufacturer = {Q(settings.Manufacturer)}; SupportPhone = {Q(settings.Phone)}; SupportHours = {Q(settings.Hours)}; SupportURL = {Q(SupportInfoRules.NormalizeUrl(settings.Url))} }}");
        sb.AppendLine("""
            $logDir = Join-Path $env:ProgramData 'WinForge\Logs'
            New-Item -ItemType Directory -Force -Path $logDir | Out-Null
            $log = Join-Path $logDir 'SupportInfo.log'
            function Write-WfLog([string]$message) { ('{0:o} {1}' -f (Get-Date), $message) | Add-Content -Path $log -Encoding UTF8 }
            $key = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\OEMInformation'
            try {
              if (-not (Test-Path $key)) { New-Item -Path $key -Force | Out-Null }
              foreach ($name in $values.Keys) {
                if ($values[$name] -ne '') { New-ItemProperty -Path $key -Name $name -Value $values[$name] -PropertyType String -Force | Out-Null }
              }
              Write-WfLog 'Informacoes OEM gravadas'
            } catch {
              Write-WfLog "FALHA informacoes OEM - $($_.Exception.Message)"
            }
            """);
        return sb.ToString().Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n", "\r\n", StringComparison.Ordinal);
    }

    private static string Q(string? value) => "'" + (value ?? string.Empty).Trim().Replace("'", "''", StringComparison.Ordinal) + "'";
}
