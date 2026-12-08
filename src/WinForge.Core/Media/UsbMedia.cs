using System.Globalization;
using System.Text.Json;

namespace WinForge.Core.Media;

/// <summary>Disco USB que pode virar pendrive de instalação. <see cref="Letters"/> são as unidades atuais (ex.: "E:").</summary>
public sealed record UsbDisk(int Number, string Name, long SizeBytes, IReadOnlyList<string> Letters)
{
    public string Label
    {
        get
        {
            var letters = Letters.Count == 0 ? string.Empty : " (" + string.Join(", ", Letters) + ")";
            return $"{Name}{letters} · {UsbMedia.FormatSize(SizeBytes)}";
        }
    }
}

/// <summary>Etapas da gravação, na ordem.</summary>
public enum UsbWriteStage
{
    Preparing,
    Formatting,
    Copying,
    Splitting,
    MakingBootable,
    Done,
}

/// <summary>Andamento lido do arquivo de status escrito pelo processo elevado.</summary>
public sealed record UsbWriteStatus(UsbWriteStage Stage, string? Letter, bool Finished, bool Succeeded, string? Message);

/// <summary>Andamento para a tela: <see cref="Percent"/> nulo quando não há como medir.</summary>
public sealed record UsbWriteProgress(UsbWriteStage Stage, double? Percent);

/// <summary>
/// Regras do pendrive de instalação (FAT32 para iniciar em UEFI e BIOS): partição de até 32 GB,
/// arquivos de até 4 GB. O install.wim maior que isso é dividido em install.swm (mesma imagem,
/// em partes; o Setup do Windows lê as partes sozinho). Nada da imagem é alterado.
/// </summary>
public static class UsbMedia
{
    public const long MinimumDiskBytes = 7L * 1000 * 1000 * 1000;

    /// <summary>Limite do Format-Volume para FAT32 (32 GB, com folga).</summary>
    public const long MaxFat32PartitionBytes = 32000L * 1024 * 1024;

    /// <summary>Maior arquivo que cabe em FAT32 (4 GB menos 1 byte).</summary>
    public const long MaxFat32FileBytes = 4L * 1024 * 1024 * 1024 - 1;

    /// <summary>Tamanho de cada parte do install.swm, em MB (abaixo de 4 GB com folga).</summary>
    public const int SplitPartMegabytes = 3800;

    /// <summary>Espaço extra para a tabela FAT e arredondamento de clusters.</summary>
    public const long SafetyMarginBytes = 256L * 1024 * 1024;

    public static long PartitionBytes(long diskBytes) => Math.Min(diskBytes, MaxFat32PartitionBytes);

    /// <summary>Motivo para não usar o disco, ou nulo quando ele serve.</summary>
    public static string? Problem(UsbDisk disk, long isoBytes, string? isoPath, string? sourceIsoPath = null)
    {
        ArgumentNullException.ThrowIfNull(disk);
        if (disk.SizeBytes < MinimumDiskBytes)
        {
            return "O pendrive precisa ter pelo menos 8 GB";
        }

        var needed = isoBytes + SafetyMarginBytes;
        if (needed > PartitionBytes(disk.SizeBytes))
        {
            return $"A ISO precisa de {FormatSize(needed)} e o pendrive comporta {FormatSize(PartitionBytes(disk.SizeBytes))}";
        }

        if (Holds(disk, isoPath))
        {
            return "A ISO está neste pendrive. Copie-a para outro disco antes";
        }

        if (Holds(disk, sourceIsoPath))
        {
            return "A ISO de origem está neste pendrive. Ele não pode ser apagado: use outro pendrive ou copie a ISO para o PC";
        }

        return null;
    }

    /// <summary>O caminho fica numa das unidades do disco (compara a letra).</summary>
    public static bool Holds(UsbDisk disk, string? path)
    {
        ArgumentNullException.ThrowIfNull(disk);
        return path is { Length: >= 2 } && path[1] == ':'
            && disk.Letters.Any(l => l.Length > 0 && char.ToUpperInvariant(l[0]) == char.ToUpperInvariant(path[0]));
    }

    /// <summary>Saída do script de listagem: objeto único ou lista com number, name, size, letters.</summary>
    public static IReadOnlyList<UsbDisk> ParseDisks(string json)
    {
        var text = (json ?? string.Empty).Trim();
        if (text.Length == 0)
        {
            return [];
        }

        using var doc = JsonDocument.Parse(text);
        var items = doc.RootElement.ValueKind == JsonValueKind.Array ? doc.RootElement.EnumerateArray().ToList() : [doc.RootElement];
        var disks = new List<UsbDisk>();
        foreach (var d in items)
        {
            if (!d.TryGetProperty("number", out var n) || !n.TryGetInt32(out var number) || number < 0
                || !d.TryGetProperty("size", out var s) || !s.TryGetInt64(out var size) || size <= 0)
            {
                continue;
            }

            var name = d.TryGetProperty("name", out var nm) && nm.GetString() is { Length: > 0 } t ? t.Trim() : "Disco USB";
            var letters = d.TryGetProperty("letters", out var l) && l.ValueKind == JsonValueKind.Array
                ? l.EnumerateArray().Select(static x => x.GetString()).OfType<string>().Where(static x => x.Length > 0).Order(StringComparer.Ordinal).ToList()
                : [];
            disks.Add(new UsbDisk(number, name, size, letters));
        }

        return [.. disks.OrderBy(static d => d.Number)];
    }

    /// <summary>Arquivo de status: <c>{"stage":"copying","letter":"E:","finished":false,"ok":false,"message":null}</c>.</summary>
    public static UsbWriteStatus? ParseStatus(string json)
    {
        var text = (json ?? string.Empty).Trim().TrimStart('﻿');
        if (text.Length == 0)
        {
            return null;
        }

        try
        {
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            var stage = root.TryGetProperty("stage", out var st) && st.GetString() is { } name
                && Enum.TryParse<UsbWriteStage>(name.Replace("-", string.Empty, StringComparison.Ordinal), ignoreCase: true, out var parsed)
                ? parsed : UsbWriteStage.Preparing;
            var letter = root.TryGetProperty("letter", out var le) && le.ValueKind == JsonValueKind.String ? le.GetString() : null;
            var finished = root.TryGetProperty("finished", out var f) && f.ValueKind == JsonValueKind.True;
            var ok = root.TryGetProperty("ok", out var o) && o.ValueKind == JsonValueKind.True;
            var message = root.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String ? m.GetString() : null;
            return new UsbWriteStatus(stage, string.IsNullOrWhiteSpace(letter) ? null : letter, finished, ok, message);
        }
        catch (JsonException)
        {
            // Arquivo sendo reescrito: tenta de novo na próxima leitura.
            return null;
        }
    }

    public static string StageText(UsbWriteStage stage) => stage switch
    {
        UsbWriteStage.Preparing => "Preparando",
        UsbWriteStage.Formatting => "Formatando o pendrive (FAT32)",
        UsbWriteStage.Copying => "Copiando os arquivos da ISO",
        UsbWriteStage.Splitting => "Dividindo install.wim em partes de até 4 GB",
        UsbWriteStage.MakingBootable => "Tornando o pendrive inicializável",
        _ => "Concluído",
    };

    public static string FormatSize(long bytes) =>
        (bytes / 1_000_000_000d).ToString(bytes >= 10_000_000_000 ? "N0" : "N1", CultureInfo.CurrentCulture) + " GB";
}
