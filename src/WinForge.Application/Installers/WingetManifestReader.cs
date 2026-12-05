namespace WinForge.Application.Installers;

/// <summary>
/// Leitura mínima do YAML do manifesto (chave: valor). Usa a última ocorrência de cada chave,
/// pois os campos do instalador escolhido vêm depois dos campos gerais. Blocos que repetem essas chaves
/// com outro sentido são ignorados: <c>AppsAndFeaturesEntries</c> (ex.: o Visual C++ 2008 x64 é um .exe,
/// mas declara ali <c>InstallerType: wix</c>) e <c>Localization</c> (nome em outro idioma).
/// </summary>
public static class WingetManifestReader
{
    private static readonly string[] IgnoredBlocks = ["AppsAndFeaturesEntries:", "Localization:"];

    public static WingetManifestInfo Parse(string yaml)
    {
        ArgumentNullException.ThrowIfNull(yaml);
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var skipIndent = -1;
        foreach (var raw in yaml.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            var trimmed = line.TrimStart(' ', '-', '\t');
            if (trimmed.Length == 0 || trimmed.StartsWith('#'))
            {
                continue;
            }

            var indent = line.Length - line.TrimStart(' ').Length;
            if (skipIndent >= 0)
            {
                // Dentro do bloco ignorado: linhas mais recuadas ou itens "- " no mesmo recuo da chave.
                if (indent > skipIndent || (indent == skipIndent && line.TrimStart(' ').StartsWith('-')))
                {
                    continue;
                }

                skipIndent = -1;
            }

            if (IgnoredBlocks.Any(b => trimmed.Equals(b, StringComparison.OrdinalIgnoreCase)))
            {
                skipIndent = indent;
                continue;
            }

            var colon = trimmed.IndexOf(':', StringComparison.Ordinal);
            if (colon <= 0)
            {
                continue;
            }

            var key = trimmed[..colon].Trim();
            var value = Unquote(trimmed[(colon + 1)..].Trim());
            if (value.Length > 0)
            {
                values[key] = value;
            }
        }

        return new WingetManifestInfo(
            Get(values, "PackageIdentifier"),
            Get(values, "PackageName"),
            Get(values, "PackageVersion"),
            Get(values, "InstallerType")?.ToLowerInvariant(),
            Get(values, "Silent"),
            Get(values, "SilentWithProgress"),
            Get(values, "Custom"));
    }

    private static string? Get(Dictionary<string, string> values, string key) => values.TryGetValue(key, out var v) ? v : null;

    private static string Unquote(string value)
    {
        var hash = value.IndexOf(" #", StringComparison.Ordinal);
        if (hash >= 0 && !value.StartsWith('"') && !value.StartsWith('\''))
        {
            value = value[..hash].TrimEnd();
        }

        return value.Length >= 2 && ((value[0] == '"' && value[^1] == '"') || (value[0] == '\'' && value[^1] == '\''))
            ? value[1..^1]
            : value;
    }
}
