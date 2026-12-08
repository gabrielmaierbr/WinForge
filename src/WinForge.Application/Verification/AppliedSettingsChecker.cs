using System.Globalization;
using System.Text.Json;
using WinForge.Application.Deployment;
using WinForge.Core.Deployment;

namespace WinForge.Application.Verification;

/// <summary>Leitura de um valor do registro: nulo quando a chave ou o valor não existe.</summary>
public interface IRegistryReader
{
    object? Read(ExpectedHive hive, string key, string name);
}

/// <summary>Grava um valor esperado (Setup Center, "Aplicar"): HKCU do usuário conectado, HKLM ou a tela de logon.</summary>
public interface IRegistryWriter
{
    void Write(ExpectedValue value);
}

public enum CheckStatus
{
    Applied,
    Partial,
    NotApplied,

    /// <summary>Nada diferente, mas algum valor não pôde ser lido (chave protegida pelo Windows, ex.: WTDS do SmartScreen).</summary>
    Unverifiable,
}

/// <summary>Resultado de um ajuste (vários valores de registro). <see cref="Problems"/> diz o que não confere.</summary>
/// <param name="Pending">Valores legíveis que não conferem (o que o botão Aplicar grava).</param>
public sealed record SettingCheck(string SettingId, string Label, CheckStatus Status, int Total, IReadOnlyList<string> Problems,
    IReadOnlyList<ExpectedValue>? Pending = null);

/// <summary>
/// Confere, somente leitura, se os valores de <c>expected-settings.json</c> estão no registro. Confere o valor
/// gravado, não o efeito: uma política que a edição ignora aparece como aplicada.
/// </summary>
public static class AppliedSettingsChecker
{
    public static async Task<ExpectedSettingsManifest?> ReadAsync(string deploymentRoot, CancellationToken cancellationToken)
    {
        var path = Path.Combine(deploymentRoot, ExpectedSettingsManifest.FileName);
        if (!File.Exists(path))
        {
            return null;
        }

        var manifest = JsonSerializer.Deserialize<ExpectedSettingsManifest>(await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false), DeploymentJson.Options)
            ?? throw new InvalidDataException($"{ExpectedSettingsManifest.FileName} vazio.");
        if (manifest.SchemaVersion != ExpectedSettingsManifest.CurrentSchemaVersion)
        {
            throw new InvalidDataException($"{ExpectedSettingsManifest.FileName} com versão {manifest.SchemaVersion} não suportada.");
        }

        return manifest;
    }

    public static IReadOnlyList<SettingCheck> Check(ExpectedSettingsManifest manifest, IRegistryReader reader)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(reader);
        var checks = new List<SettingCheck>();
        foreach (var group in manifest.Values.GroupBy(static v => v.SettingId))
        {
            var problems = new List<string>();
            var pending = new List<ExpectedValue>();
            var unreadable = 0;
            var total = 0;
            foreach (var v in group)
            {
                total++;
                object? actual;
                try
                {
                    actual = reader.Read(v.Hive, v.Key, v.Name);
                }
                catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
                {
                    problems.Add($"{Where(v)}: o Windows não deixa ler (protegido)");
                    unreadable++;
                    continue;
                }

                if (actual is null)
                {
                    problems.Add($"{Where(v)}: ausente (esperado {Show(v.Value)})");
                    pending.Add(v);
                }
                else if (!Matches(v, actual))
                {
                    problems.Add($"{Where(v)}: {Show(Format(actual))} (esperado {Show(v.Value)})");
                    pending.Add(v);
                }
            }

            var status = problems.Count == 0 ? CheckStatus.Applied
                : pending.Count == 0 ? CheckStatus.Unverifiable
                : pending.Count + unreadable == total ? CheckStatus.NotApplied
                : CheckStatus.Partial;
            checks.Add(new SettingCheck(group.Key, SettingLabels.For(group.Key), status, total, problems, pending));
        }

        return checks;
    }

    public static bool Matches(ExpectedValue expected, object actual)
    {
        ArgumentNullException.ThrowIfNull(expected);
        return expected.Kind == "dWord"
            ? long.TryParse(expected.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var want) && actual switch
            {
                int i => unchecked((uint)i) == unchecked((uint)want) || i == want,
                long l => l == want,
                _ => false,
            }
            : actual is string s && string.Equals(s, expected.Value, StringComparison.OrdinalIgnoreCase);
    }

    private static string Format(object value) => value switch
    {
        int i => i.ToString(CultureInfo.InvariantCulture),
        string s => s,
        byte[] b => "binário",
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "?",
    };

    private static string Show(string value) => value.Length == 0 ? "vazio" : value;

    /// <summary>Último trecho da chave + nome do valor (ex.: <c>HKLM\…\WindowsUpdate\AU\AUOptions</c>).</summary>
    private static string Where(ExpectedValue v)
    {
        var parts = v.Key.Split('\\');
        var tail = parts.Length > 2 ? string.Join('\\', parts[^2..]) : v.Key;
        var name = v.Name.Length == 0 ? "(padrão)" : v.Name;
        return Hive(v.Hive) + @"\…\" + tail + @"\" + name;
    }

    private static string Hive(ExpectedHive hive) => hive switch
    {
        ExpectedHive.Machine => "HKLM",
        ExpectedHive.LogonScreen => @"HKU\.DEFAULT",
        _ => "HKCU",
    };
}
