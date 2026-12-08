using System.Globalization;
using System.Text;
using WinForge.Application.Deployment;
using WinForge.Core.Deployment;
using WinForge.Core.Diagnostics;
using WinForge.Core.Drivers;
using WinForge.Application.Drivers;

namespace WinForge.Application.Diagnostics;

public sealed record ReportPackage(string Id, string Name, PackageStatus Status, int Attempts, int? ExitCode, string? Message);

/// <summary>Relatório local do Setup Center (docs/05): sem telemetria, sem senhas, identificadores opcionais.</summary>
public sealed record SetupReport(
    int ReportVersion,
    DateTime GeneratedUtc,
    string WinForgeVersion,
    Guid? DeploymentId,
    bool QueueRebootPending,
    IReadOnlyList<ReportPackage> Packages,
    DiagnosticsSnapshot? Diagnostics,
    bool IdentifiersHidden,
    IReadOnlyList<DriverRestoreResult>? Drivers = null)
{
    public const int CurrentVersion = 1;
    public const string HiddenValue = "(oculto)";
}

public static class SetupReportBuilder
{
    public static SetupReport Build(
        PackagesManifest? manifest,
        DeploymentState? state,
        DiagnosticsSnapshot? diagnostics,
        bool hideIdentifiers,
        DateTime generatedUtc,
        string winForgeVersion,
        IReadOnlyList<DriverRestoreResult>? drivers = null)
    {
        var packages = new List<ReportPackage>();
        if (manifest is not null)
        {
            foreach (var package in manifest.Packages.OrderBy(static p => p.Order))
            {
                var run = state?.Packages.FirstOrDefault(r => r.Id == package.Id);
                packages.Add(new ReportPackage(package.Id, package.Name, run?.Status ?? PackageStatus.Pending,
                    run?.Attempts ?? 0, run?.ExitCode, run?.Message));
            }
        }

        if (diagnostics is not null && hideIdentifiers)
        {
            diagnostics = diagnostics with
            {
                Items = [.. diagnostics.Items.Select(static i => i.IsIdentifier && i.Status == ProbeStatus.Available ? i with { Value = SetupReport.HiddenValue } : i)],
            };
        }

        return new SetupReport(SetupReport.CurrentVersion, generatedUtc, winForgeVersion, manifest?.DeploymentId,
            state?.RebootPending ?? false, packages, diagnostics, hideIdentifiers, drivers);
    }

    public static string PackageStatusLabel(PackageStatus status) => status switch
    {
        PackageStatus.Pending => "Não executado",
        PackageStatus.Running => "Em andamento",
        PackageStatus.Succeeded => "Concluído",
        PackageStatus.RebootPending => "Concluído · reinício pendente",
        PackageStatus.Failed => "Falhou",
        PackageStatus.Unknown => "Interrompido",
        PackageStatus.Skipped => "Ignorado",
        _ => status.ToString(),
    };

    public static string ToMarkdown(SetupReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        var culture = CultureInfo.GetCultureInfo("pt-BR");
        var sb = new StringBuilder();
        sb.AppendLine("# Relatório do WinForge Setup Center");
        sb.AppendLine();
        sb.AppendLine(CultureInfo.InvariantCulture, $"- Gerado em: {report.GeneratedUtc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)} UTC");
        sb.AppendLine(CultureInfo.InvariantCulture, $"- WinForge: {report.WinForgeVersion}");
        if (report.DeploymentId is { } id)
        {
            sb.AppendLine(CultureInfo.InvariantCulture, $"- Implantação: {id}");
        }

        sb.AppendLine(CultureInfo.InvariantCulture, $"- Reinício pendente pela fila: {(report.QueueRebootPending ? "sim" : "não")}");
        if (report.IdentifiersHidden)
        {
            sb.AppendLine("- Identificadores (MAC) ocultos");
        }

        sb.AppendLine();
        sb.AppendLine("## Aplicativos");
        sb.AppendLine();
        if (report.Packages.Count == 0)
        {
            sb.AppendLine("Nenhum aplicativo na fila.");
        }
        else
        {
            sb.AppendLine("| Aplicativo | Resultado | Tentativas | Código | Observação |");
            sb.AppendLine("|---|---|---|---|---|");
            foreach (var p in report.Packages)
            {
                sb.AppendLine(culture, $"| {Cell(p.Name)} | {PackageStatusLabel(p.Status)} | {p.Attempts} | {p.ExitCode?.ToString(CultureInfo.InvariantCulture) ?? "—"} | {Cell(p.Message ?? string.Empty)} |");
            }
        }

        if (report.Drivers is { Count: > 0 } drivers)
        {
            sb.AppendLine();
            sb.AppendLine("## Drivers restaurados");
            sb.AppendLine();
            sb.AppendLine("| Driver | Pacote | Resultado | Código | Observação |");
            sb.AppendLine("|---|---|---|---|---|");
            foreach (var d in drivers)
            {
                sb.AppendLine(CultureInfo.InvariantCulture, $"| {Cell(d.Name ?? d.PublishedName)} | {d.PublishedName} | {DriverRestoreService.StatusLabel(d.Status)} | {d.ExitCode?.ToString(CultureInfo.InvariantCulture) ?? "—"} | {Cell(d.Message ?? string.Empty)} |");
            }
        }

        if (report.Diagnostics is { } diagnostics)
        {
            sb.AppendLine();
            sb.AppendLine(CultureInfo.InvariantCulture, $"## Diagnóstico ({diagnostics.CollectedUtc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} UTC)");
            foreach (var group in diagnostics.Items.GroupBy(static i => i.Group))
            {
                sb.AppendLine();
                sb.AppendLine(CultureInfo.InvariantCulture, $"### {DiagnosticCatalog.GroupTitle(group.Key)}");
                sb.AppendLine();
                foreach (var item in group)
                {
                    var value = item.Status == ProbeStatus.Available
                        ? item.Value ?? string.Empty
                        : DiagnosticCatalog.StatusLabel(item.Status) + (item.Value is { Length: > 0 } v ? $" ({v})" : string.Empty);
                    sb.AppendLine(CultureInfo.InvariantCulture, $"- **{item.Label}:** {value.Replace(Environment.NewLine, "; ", StringComparison.Ordinal)}");
                }
            }

            sb.AppendLine();
            sb.AppendLine("### BitLocker (somente leitura)");
            sb.AppendLine();
            var bl = diagnostics.BitLocker;
            if (bl.Status != ProbeStatus.Available)
            {
                sb.AppendLine(CultureInfo.InvariantCulture, $"- {DiagnosticCatalog.StatusLabel(bl.Status)}{(bl.Message is { Length: > 0 } m ? $" ({m})" : string.Empty)}");
            }

            foreach (var v in bl.Volumes)
            {
                sb.AppendLine(CultureInfo.InvariantCulture, $"- {v.MountPoint} · {BitLockerText.VolumeStatus(v.VolumeStatus, v.EncryptionPercentage)} · proteção {BitLockerText.Protection(v.ProtectionStatus)}");
            }

            sb.AppendLine(CultureInfo.InvariantCulture, $"- Criptografia automática: {BitLockerText.Preference(bl)}");
        }

        return sb.ToString();
    }

    /// <summary>Grava <c>relatorio-AAAAMMDD-HHMMSS.json</c> e <c>.md</c> na pasta e devolve os caminhos.</summary>
    public static async Task<(string Json, string Markdown)> WriteAsync(SetupReport report, string folder, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(report);
        Directory.CreateDirectory(folder);
        var stamp = report.GeneratedUtc.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var json = Path.Combine(folder, $"relatorio-{stamp}.json");
        var markdown = Path.Combine(folder, $"relatorio-{stamp}.md");
        await File.WriteAllTextAsync(json, DeploymentJson.Serialize(report), new UTF8Encoding(false), cancellationToken).ConfigureAwait(false);
        await File.WriteAllTextAsync(markdown, ToMarkdown(report), new UTF8Encoding(false), cancellationToken).ConfigureAwait(false);
        return (json, markdown);
    }

    private static string Cell(string text) => text.Replace("|", "/", StringComparison.Ordinal).Replace(Environment.NewLine, " ", StringComparison.Ordinal);
}

/// <summary>Textos em português para os valores do Get-BitLockerVolume.</summary>
public static class BitLockerText
{
    public static string VolumeStatus(string status, int? percent) => status switch
    {
        "FullyDecrypted" => "não criptografado",
        "FullyEncrypted" => "criptografado",
        "EncryptionInProgress" => $"criptografando{Percent(percent)}",
        "DecryptionInProgress" => $"descriptografando{Percent(percent)}",
        "EncryptionPaused" => $"criptografia pausada{Percent(percent)}",
        "DecryptionPaused" => $"descriptografia pausada{Percent(percent)}",
        _ => status.Length == 0 ? "desconhecido" : status,
    };

    public static string Protection(string status) => status switch
    {
        "On" => "ligada",
        "Off" => "desligada",
        _ => "desconhecida",
    };

    public static string VolumeType(string type) => type switch
    {
        "OperatingSystem" => "Sistema",
        "FixedData" or "Data" => "Dados",
        "Removable" => "Removível",
        _ => type,
    };

    public static string Preference(BitLockerSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var text = snapshot.AutomaticEncryptionPrevented switch
        {
            true => "impedida neste computador",
            false => "permitida (definida explicitamente)",
            null => "padrão do Windows (pode criptografar sozinho)",
        };
        return snapshot.PolicyManaged ? text + " · há política da organização" : text;
    }

    private static string Percent(int? percent) => percent is { } p ? $" ({p}%)" : string.Empty;
}
