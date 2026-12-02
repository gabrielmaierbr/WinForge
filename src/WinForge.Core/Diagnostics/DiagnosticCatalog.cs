using System.Globalization;

namespace WinForge.Core.Diagnostics;

/// <summary>
/// Itens do diagnóstico: identificador estável (o coletor devolve só id, estado e valor bruto),
/// grupo, rótulo em português e a formatação do valor bruto.
/// Várias entradas no mesmo valor são separadas por <c>;</c> e os campos por <c>|</c>.
/// </summary>
public static class DiagnosticCatalog
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    public sealed record Entry(string Id, DiagnosticGroup Group, string Label, bool IsIdentifier, Func<string, string> Format);

    public static IReadOnlyList<Entry> Entries { get; } =
    [
        new("system.name", DiagnosticGroup.System, "Nome do computador", false, Plain),
        new("system.membership", DiagnosticGroup.System, "Domínio / grupo de trabalho", false, Membership),
        new("system.os", DiagnosticGroup.System, "Windows", false, Os),
        new("system.build", DiagnosticGroup.System, "Versão", false, Plain),
        new("system.uptime", DiagnosticGroup.System, "Ligado há", false, Uptime),
        new("hardware.manufacturer", DiagnosticGroup.Hardware, "Fabricante", false, Plain),
        new("hardware.model", DiagnosticGroup.Hardware, "Modelo", false, Plain),
        new("hardware.cpu", DiagnosticGroup.Hardware, "Processador", false, Plain),
        new("hardware.cores", DiagnosticGroup.Hardware, "Núcleos", false, Cores),
        new("hardware.memory", DiagnosticGroup.Hardware, "Memória", false, Bytes),
        new("hardware.board", DiagnosticGroup.Hardware, "Placa-mãe", false, Plain),
        new("hardware.firmware", DiagnosticGroup.Hardware, "BIOS / UEFI", false, Plain),
        new("storage.disks", DiagnosticGroup.Storage, "Discos", false, Disks),
        new("storage.volumes", DiagnosticGroup.Storage, "Volumes", false, Volumes),
        new("network.adapters", DiagnosticGroup.Network, "Adaptadores", false, Adapters),
        new("network.ipv4", DiagnosticGroup.Network, "IPv4", false, Ipv4),
        new("network.connectivity", DiagnosticGroup.Network, "Conectividade", false, Connectivity),
        new("network.mac", DiagnosticGroup.Network, "Endereço MAC", true, Mac),
        new("security.tpm", DiagnosticGroup.Security, "TPM", false, Tpm),
        new("security.secureboot", DiagnosticGroup.Security, "Inicialização segura", false, SecureBoot),
        new("security.hvci", DiagnosticGroup.Security, "Integridade de memória", false, OnOff),
        new("security.defender", DiagnosticGroup.Security, "Microsoft Defender", false, Defender),
        new("licensing.activation", DiagnosticGroup.Licensing, "Ativação do Windows", false, Activation),
        new("devices.problems", DiagnosticGroup.Devices, "Dispositivos com problema", false, DeviceProblems),
        new("reboot.pending", DiagnosticGroup.Reboot, "Reinício pendente do Windows", false, RebootPending),
    ];

    public static Entry? Find(string id) => Entries.FirstOrDefault(e => e.Id == id);

    public static string GroupTitle(DiagnosticGroup group) => group switch
    {
        DiagnosticGroup.System => "Sistema",
        DiagnosticGroup.Hardware => "Hardware",
        DiagnosticGroup.Storage => "Armazenamento",
        DiagnosticGroup.Network => "Rede",
        DiagnosticGroup.Security => "Segurança",
        DiagnosticGroup.Licensing => "Licenciamento",
        DiagnosticGroup.Devices => "Dispositivos",
        DiagnosticGroup.Reboot => "Reinício",
        _ => group.ToString(),
    };

    public static string StatusLabel(ProbeStatus status) => status switch
    {
        ProbeStatus.Available => "Disponível",
        ProbeStatus.Unavailable => "Não disponível neste computador",
        ProbeStatus.AccessDenied => "Requer administrador",
        ProbeStatus.Timeout => "Tempo esgotado",
        ProbeStatus.Error => "Não foi possível ler",
        _ => status.ToString(),
    };

    /// <summary>Formata o valor bruto; se o formato for inesperado, devolve o texto como veio.</summary>
    public static string FormatValue(Entry entry, string raw)
    {
        ArgumentNullException.ThrowIfNull(entry);
        try
        {
            return entry.Format(raw.Trim());
        }
        catch (Exception ex) when (ex is FormatException or IndexOutOfRangeException or OverflowException)
        {
            return raw;
        }
    }

    public static string FormatBytes(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double value = bytes;
        var unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        return string.Format(PtBr, unit >= 3 ? "{0:N1} {1}" : "{0:N0} {1}", value, units[unit]);
    }

    private static string Plain(string raw) => raw;

    private static string[] SplitEntries(string raw) => raw.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static string[] Fields(string entry) => entry.Split('|');

    private static string Lines(string raw, Func<string[], string> line) =>
        string.Join(Environment.NewLine, SplitEntries(raw).Select(e => line(Fields(e))));

    private static string Membership(string raw)
    {
        var f = Fields(raw);
        return f[0] == "domain" ? $"Domínio {f[1]}" : $"Grupo de trabalho {f[1]}";
    }

    private static string Os(string raw)
    {
        var f = Fields(raw);
        return f.Length > 1 && f[1].Length > 0 ? $"{f[0]} ({f[1]})" : f[0];
    }

    private static string Uptime(string raw)
    {
        var minutes = long.Parse(raw, CultureInfo.InvariantCulture);
        var span = TimeSpan.FromMinutes(minutes);
        return span.TotalDays >= 1
            ? $"{(int)span.TotalDays} d {span.Hours} h {span.Minutes} min"
            : span.TotalHours >= 1 ? $"{span.Hours} h {span.Minutes} min" : $"{span.Minutes} min";
    }

    private static string Cores(string raw)
    {
        var f = Fields(raw);
        return $"{f[0]} núcleos · {f[1]} threads";
    }

    private static string Bytes(string raw) => FormatBytes(long.Parse(raw, CultureInfo.InvariantCulture));

    private static string Disks(string raw) => Lines(raw, f =>
    {
        // Nome|Tipo de mídia|Barramento|Tamanho. Tipo "Unspecified" não é tratado como SSD nem HDD.
        var media = f[1] switch
        {
            "SSD" => "SSD",
            "HDD" => "HDD",
            _ => null,
        };
        var kind = string.Join(" ", new[] { media, f[2] }.Where(static s => !string.IsNullOrEmpty(s)));
        return $"{f[0]} · {FormatBytes(long.Parse(f[3], CultureInfo.InvariantCulture))}" + (kind.Length > 0 ? $" · {kind}" : string.Empty);
    });

    private static string Volumes(string raw) => Lines(raw, f =>
    {
        var free = long.Parse(f[1], CultureInfo.InvariantCulture);
        var size = long.Parse(f[2], CultureInfo.InvariantCulture);
        return $"{f[0]}: {FormatBytes(free)} livres de {FormatBytes(size)}";
    });

    private static string Adapters(string raw) => Lines(raw, f =>
    {
        var status = f[2] switch
        {
            "Up" => "conectado",
            "Disconnected" => "desconectado",
            "Disabled" => "desativado",
            _ => f[2],
        };
        var speed = f.Length > 3 && f[3].Length > 0 && f[2] == "Up" ? $" · {f[3]}" : string.Empty;
        return $"{f[0]} ({f[1]}) · {status}{speed}";
    });

    private static string Ipv4(string raw) => Lines(raw, f =>
    {
        var text = $"{f[0]}: {f[1].Replace(",", ", ", StringComparison.Ordinal)}";
        if (f.Length > 2 && f[2].Length > 0)
        {
            text += $"{Environment.NewLine}Gateway: {f[2]}";
        }

        if (f.Length > 3 && f[3].Length > 0)
        {
            text += $"{Environment.NewLine}DNS: {f[3].Replace(",", ", ", StringComparison.Ordinal)}";
        }

        return text;
    });

    private static string Connectivity(string raw) => Lines(raw, f => f[1] switch
    {
        "Internet" => $"{f[0]}: internet",
        "LocalNetwork" or "Subnet" => $"{f[0]}: somente rede local",
        "NoTraffic" => $"{f[0]}: sem tráfego",
        _ => $"{f[0]}: {f[1]}",
    });

    private static string Mac(string raw) => Lines(raw, f => $"{f[0]}: {f[1]}");

    private static string Tpm(string raw)
    {
        var f = Fields(raw);
        if (!bool.Parse(f[0]))
        {
            return "Não encontrado";
        }

        var version = f.Length > 2 && f[2].Length > 0 ? $" {f[2]}" : string.Empty;
        // Presente não significa pronto (docs/05).
        return bool.Parse(f[1]) ? $"Presente{version} · pronto" : $"Presente{version} · não está pronto";
    }

    private static string SecureBoot(string raw) => raw switch
    {
        "on" => "Ativada",
        "off" => "Suportada, mas desativada",
        "bios" => "Não suportada (BIOS legado)",
        _ => raw,
    };

    private static string OnOff(string raw) => raw switch
    {
        "on" => "Ativada",
        "off" => "Desativada",
        _ => raw,
    };

    private static string Defender(string raw)
    {
        var f = Fields(raw);
        if (!bool.Parse(f[0]))
        {
            return "Antivírus desativado";
        }

        return bool.Parse(f[1]) ? "Ativo · proteção em tempo real ligada" : "Ativo · proteção em tempo real desligada";
    }

    /// <summary>LicenseStatus do SoftwareLicensingProduct. A chave nunca é lida.</summary>
    private static string Activation(string raw)
    {
        var f = Fields(raw);
        var status = int.Parse(f[0], CultureInfo.InvariantCulture) switch
        {
            0 => "Não licenciado",
            1 => "Ativado",
            2 => "Período de carência inicial",
            3 => "Período de carência adicional",
            4 => "Carência por cópia não original",
            5 => "Notificação (não ativado)",
            6 => "Carência estendida",
            _ => $"Estado {f[0]}",
        };
        return f.Length > 1 && f[1].Length > 0 ? $"{status} · {f[1]}" : status;
    }

    private static string DeviceProblems(string raw)
    {
        var f = Fields(raw);
        var count = int.Parse(f[0], CultureInfo.InvariantCulture);
        if (count == 0)
        {
            return "Nenhum";
        }

        var names = f.Skip(1).Where(static n => n.Length > 0).ToArray();
        var header = count == 1 ? "1 dispositivo" : $"{count} dispositivos";
        return names.Length == 0 ? header : header + Environment.NewLine + string.Join(Environment.NewLine, names);
    }

    private static string RebootPending(string raw)
    {
        if (raw == "none")
        {
            return "Não";
        }

        var reasons = raw.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(static r => r switch
        {
            "cbs" => "componentes do Windows",
            "wu" => "Windows Update",
            "pfro" => "arquivos aguardando substituição",
            _ => r,
        });
        return "Sim · " + string.Join(", ", reasons);
    }
}
