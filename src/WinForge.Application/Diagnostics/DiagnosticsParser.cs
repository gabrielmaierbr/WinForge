using System.Text.Json;
using WinForge.Core.Diagnostics;

namespace WinForge.Application.Diagnostics;

/// <summary>
/// Lê a saída JSON do coletor (<c>{ items: [{id, status, value}], bitlocker: {...} }</c>)
/// e monta o retrato na ordem do <see cref="DiagnosticCatalog"/>. Itens que não vieram ficam como erro,
/// nunca como valor vazio ou zero.
/// </summary>
public static class DiagnosticsParser
{
    public static DiagnosticsSnapshot Parse(string json, DateTime collectedUtc)
    {
        using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 16 });
        var root = document.RootElement;

        var raw = new Dictionary<string, (ProbeStatus Status, string? Value)>(StringComparer.Ordinal);
        if (root.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in items.EnumerateArray())
            {
                var id = String(item, "id");
                if (id is not null)
                {
                    raw[id] = (Status(String(item, "status")), String(item, "value"));
                }
            }
        }

        var list = new List<DiagnosticItem>(DiagnosticCatalog.Entries.Count);
        foreach (var entry in DiagnosticCatalog.Entries)
        {
            if (!raw.TryGetValue(entry.Id, out var found))
            {
                list.Add(new DiagnosticItem(entry.Id, entry.Group, entry.Label, ProbeStatus.Error, "Não coletado.", entry.IsIdentifier));
                continue;
            }

            var value = found.Status == ProbeStatus.Available && found.Value is not null
                ? DiagnosticCatalog.FormatValue(entry, found.Value)
                : found.Value;
            list.Add(new DiagnosticItem(entry.Id, entry.Group, entry.Label, found.Status, value, entry.IsIdentifier));
        }

        var bitLocker = root.TryGetProperty("bitlocker", out var bl) && bl.ValueKind == JsonValueKind.Object
            ? ParseBitLocker(bl)
            : BitLockerSnapshot.NotCollected(ProbeStatus.Error, "Não coletado.");

        return new DiagnosticsSnapshot(collectedUtc, list, bitLocker);
    }

    /// <summary>Retrato com todos os itens no mesmo estado (ex.: o coletor inteiro excedeu o tempo).</summary>
    public static DiagnosticsSnapshot Failed(ProbeStatus status, string message, DateTime collectedUtc) => new(
        collectedUtc,
        [.. DiagnosticCatalog.Entries.Select(e => new DiagnosticItem(e.Id, e.Group, e.Label, status, message, e.IsIdentifier))],
        BitLockerSnapshot.NotCollected(status, message));

    private static BitLockerSnapshot ParseBitLocker(JsonElement bl)
    {
        var volumes = new List<BitLockerVolumeInfo>();
        if (bl.TryGetProperty("volumes", out var array) && array.ValueKind == JsonValueKind.Array)
        {
            foreach (var v in array.EnumerateArray())
            {
                int? percent = v.TryGetProperty("encryptionPercentage", out var p) && p.ValueKind == JsonValueKind.Number ? p.GetInt32() : null;
                volumes.Add(new BitLockerVolumeInfo(
                    String(v, "mountPoint") ?? "?",
                    String(v, "volumeType") ?? string.Empty,
                    String(v, "volumeStatus") ?? string.Empty,
                    String(v, "protectionStatus") ?? string.Empty,
                    percent,
                    String(v, "encryptionMethod")));
            }
        }

        bool? prevented = bl.TryGetProperty("preventDeviceEncryption", out var pde) && pde.ValueKind == JsonValueKind.Number
            ? pde.GetInt32() != 0
            : null;
        var policy = bl.TryGetProperty("policyManaged", out var pm) && pm.ValueKind == JsonValueKind.True;

        return new BitLockerSnapshot(Status(String(bl, "status")), volumes, prevented, policy, String(bl, "message"));
    }

    private static string? String(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) ? value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => value.GetRawText(),
            _ => null,
        } : null;

    private static ProbeStatus Status(string? text) => text switch
    {
        "available" => ProbeStatus.Available,
        "unavailable" => ProbeStatus.Unavailable,
        "accessDenied" => ProbeStatus.AccessDenied,
        "timeout" => ProbeStatus.Timeout,
        _ => ProbeStatus.Error,
    };
}
