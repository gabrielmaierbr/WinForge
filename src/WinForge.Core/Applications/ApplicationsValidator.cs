using WinForge.Core.Validation;

namespace WinForge.Core.Applications;

/// <summary>Validação dos aplicativos da fila.</summary>
public static class ApplicationsValidator
{
    private static readonly string[] MsiReservedSwitches = ["/i", "/x", "/qn", "/q", "/quiet", "/passive", "/norestart", "/l*v"];

    public static IReadOnlyList<ValidationIssue> Validate(ApplicationsSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var issues = new List<ValidationIssue>();
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var p in settings.Packages)
        {
            var field = $"apps.{p.Id}";
            if (!ids.Add(p.Id))
            {
                issues.Add(Error("apps.duplicateId", field, $"Pacote repetido: '{p.Name}'."));
            }

            if (!p.Include)
            {
                continue;
            }

            if (p.Kind == InstallerKind.Exe && p.Mode == InstallMode.Silent && p.Arguments.Count == 0)
            {
                issues.Add(Error("apps.silentWithoutArguments", field,
                    $"'{p.Name}': EXE no modo silencioso precisa dos argumentos do fabricante (ex.: /S). O WinForge não adivinha."));
            }

            if (p.Mode == InstallMode.Custom && p.Arguments.Count == 0)
            {
                issues.Add(Error("apps.customWithoutArguments", field, $"'{p.Name}': informe os argumentos personalizados."));
            }

            if (p.Kind == InstallerKind.Msi && p.Arguments.Any(a => MsiReservedSwitches.Contains(a, StringComparer.OrdinalIgnoreCase)))
            {
                issues.Add(new ValidationIssue("apps.msiReservedSwitch", field,
                    $"'{p.Name}': /i, /qn, /norestart e log já são definidos pelo WinForge; remova-os dos argumentos.",
                    ValidationSeverity.Warning));
            }

            if (p.RequiresNetwork)
            {
                issues.Add(new ValidationIssue("apps.requiresNetwork", field,
                    $"'{p.Name}' precisa de internet durante a instalação; ficará no fim da fila.", ValidationSeverity.Warning));
            }

            if (p.Signer is null)
            {
                issues.Add(new ValidationIssue("apps.unsigned", field,
                    $"'{p.Name}' não tem assinatura digital válida. Confira a procedência antes de incluir.", ValidationSeverity.Warning));
            }
        }

        return issues;
    }

    private static ValidationIssue Error(string code, string field, string message) => new(code, field, message, ValidationSeverity.Error);
}
