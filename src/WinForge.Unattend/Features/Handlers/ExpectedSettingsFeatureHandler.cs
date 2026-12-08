using System.Text.Json;
using System.Text.Json.Serialization;
using WinForge.Core.Deployment;
using WinForge.Unattend.Personalization;

namespace WinForge.Unattend.Features.Handlers;

/// <summary>
/// Grava <c>expected-settings.json</c> com os valores de registro de Personalização e Segurança, para o
/// Setup Center conferir o que foi aplicado. Valores de RunOnce ficam de fora (o Windows os apaga ao rodar), assim como
/// os ajustes temporários da instalação (<see cref="TemporarySettingIds"/>), que o próprio WinForge desfaz depois.
/// </summary>
public sealed class ExpectedSettingsFeatureHandler : IFeatureHandler
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    /// <summary>Ajustes que valem só durante a instalação: o valor esperado some de propósito.</summary>
    public static IReadOnlySet<string> TemporarySettingIds { get; } =
        new HashSet<string>(["updates.skipSetup", "updates.blockDriversDuringSetup"], StringComparer.Ordinal);

    public string Id => "expectedSettings";

    public void Apply(FeatureCompilationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var manifest = Build(PersonalizationPlanner.Plan(context.Project.Personalization)
            .Concat(SecurityPlanner.Plan(context.Project.EffectiveSecurity()).Edits));
        if (manifest.Values.Count > 0)
        {
            context.AddAsset(new GeneratedAsset(ExpectedSettingsManifest.FileName, JsonSerializer.Serialize(manifest, Json)));
        }
    }

    /// <summary>Um valor por chave+nome (o último vence, como na gravação).</summary>
    public static ExpectedSettingsManifest Build(IEnumerable<RegistryEdit> edits)
    {
        ArgumentNullException.ThrowIfNull(edits);
        var values = new List<ExpectedValue>();
        var index = new Dictionary<(ExpectedHive, string, string), int>();
        foreach (var e in edits.Where(static e => !e.Key.EndsWith(@"\RunOnce", StringComparison.OrdinalIgnoreCase) && !TemporarySettingIds.Contains(e.SettingId)))
        {
            var hive = e.Hive switch
            {
                RegistryHive.Machine => ExpectedHive.Machine,
                RegistryHive.LogonScreen => ExpectedHive.LogonScreen,
                _ => ExpectedHive.CurrentUser,
            };
            var kind = e.Kind switch
            {
                RegistryValueKind.DWord => "dWord",
                RegistryValueKind.ExpandText => "expandText",
                _ => "text",
            };
            var value = new ExpectedValue(e.SettingId, hive, e.Key, e.Name, kind, e.Value);
            var key = (hive, e.Key.ToUpperInvariant(), e.Name.ToUpperInvariant());
            if (index.TryGetValue(key, out var at))
            {
                values[at] = value;
            }
            else
            {
                index[key] = values.Count;
                values.Add(value);
            }
        }

        return new ExpectedSettingsManifest(ExpectedSettingsManifest.CurrentSchemaVersion, values);
    }
}
