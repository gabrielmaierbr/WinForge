using System.Globalization;
using System.Text.RegularExpressions;

namespace WinForge.Core.Network;

/// <summary>Adaptador físico conectado, como está agora (somente leitura).</summary>
/// <param name="InterfaceIndex">Índice revalidado antes de aplicar (o nome pode estar traduzido).</param>
/// <param name="DnsIsStatic">DNS definido manualmente (falso = vem do DHCP).</param>
public sealed record NetworkAdapterInfo(
    int InterfaceIndex,
    string Alias,
    string Description,
    bool Dhcp,
    string? Ipv4,
    int? PrefixLength,
    string? Gateway,
    IReadOnlyList<string> DnsServers,
    bool DnsIsStatic)
{
    public string? Mask => PrefixLength is { } p ? Ipv4Text.MaskFromPrefix(p) : null;

    public string Display => $"{Alias} — {Description}";
}

/// <summary>DNS antes da alteração, para desfazer (<c>State\dns-snapshot.json</c>).</summary>
public sealed record DnsSnapshot(int InterfaceIndex, string Alias, IReadOnlyList<string> Servers, bool WasStatic, DateTime TakenUtc);

public static partial class Ipv4Text
{
    /// <summary>IPv4 estrito: quatro números de 0 a 255, sem zeros à esquerda; recusa 0.0.0.0 e 255.255.255.255.</summary>
    public static bool IsValidAddress(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || !Dotted().IsMatch(text.Trim()))
        {
            return false;
        }

        var parts = text.Trim().Split('.');
        if (parts.Any(static p => p.Length > 1 && p[0] == '0'))
        {
            return false;
        }

        var bytes = parts.Select(static p => int.Parse(p, CultureInfo.InvariantCulture)).ToArray();
        return bytes.All(static b => b <= 255) && !bytes.All(static b => b == 0) && !bytes.All(static b => b == 255);
    }

    /// <summary>Prefixo CIDR → máscara decimal (24 → 255.255.255.0).</summary>
    public static string MaskFromPrefix(int prefix)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(prefix);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(prefix, 32);
        var mask = prefix == 0 ? 0u : uint.MaxValue << (32 - prefix);
        return string.Join('.', new[] { mask >> 24, (mask >> 16) & 255, (mask >> 8) & 255, mask & 255 });
    }

    [GeneratedRegex(@"^\d{1,3}\.\d{1,3}\.\d{1,3}\.\d{1,3}$", RegexOptions.CultureInvariant)]
    private static partial Regex Dotted();
}

/// <summary>Validação dos campos de DNS: primário obrigatório no modo manual, secundário opcional.</summary>
public static class DnsInput
{
    public static IReadOnlyList<string> Validate(string? primary, string? secondary, out IReadOnlyList<string> servers)
    {
        var errors = new List<string>();
        var list = new List<string>();
        if (string.IsNullOrWhiteSpace(primary))
        {
            errors.Add("Informe o DNS primário.");
        }
        else if (!Ipv4Text.IsValidAddress(primary))
        {
            errors.Add("DNS primário inválido. Use um IPv4, por exemplo 192.168.0.10.");
        }
        else
        {
            list.Add(primary.Trim());
        }

        if (!string.IsNullOrWhiteSpace(secondary))
        {
            if (!Ipv4Text.IsValidAddress(secondary))
            {
                errors.Add("DNS secundário inválido.");
            }
            else if (!list.Contains(secondary.Trim()))
            {
                list.Add(secondary.Trim());
            }
        }

        servers = list;
        return errors;
    }
}

/// <summary>Ingresso em domínio Active Directory existente (Etapa 5): validação de nome e conta.</summary>
public static partial class DomainInput
{
    /// <summary>Nome DNS do domínio, ex.: <c>empresa.local</c>. Pelo menos dois rótulos.</summary>
    public static string? ValidateDomain(string? domain)
    {
        if (string.IsNullOrWhiteSpace(domain))
        {
            return "Informe o domínio, por exemplo empresa.local.";
        }

        var d = domain.Trim();
        return d.Length <= 253 && DomainName().IsMatch(d) ? null : "Domínio inválido. Use o nome DNS completo, por exemplo empresa.local.";
    }

    public static string? ValidateAccount(string? account) =>
        string.IsNullOrWhiteSpace(account) ? "Informe uma conta existente no domínio." : null;

    /// <summary>"joao" vira "EMPRESA\joao" (NetBIOS = primeiro rótulo); "EMPRESA\joao" e "joao@empresa.local" ficam como estão.</summary>
    public static string NormalizeAccount(string account, string domain)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(domain);
        var a = account.Trim();
        if (a.Contains('\\', StringComparison.Ordinal) || a.Contains('@', StringComparison.Ordinal))
        {
            return a;
        }

        return $"{domain.Trim().Split('.')[0].ToUpperInvariant()}\\{a}";
    }

    [GeneratedRegex(@"^(?=.{1,253}$)([A-Za-z0-9]([A-Za-z0-9-]{0,61}[A-Za-z0-9])?\.)+[A-Za-z0-9]([A-Za-z0-9-]{0,61}[A-Za-z0-9])?$", RegexOptions.CultureInvariant)]
    private static partial Regex DomainName();
}

/// <summary>IPv4 fixo de um adaptador. Gateway opcional (rede sem saída).</summary>
public sealed record Ipv4Static(string Address, int PrefixLength, string? Gateway);

/// <summary>IP anterior à alteração, para desfazer (<c>State\ip-snapshot.json</c>).</summary>
public sealed record IpSnapshot(int InterfaceIndex, string Alias, bool WasDhcp, string? Address, int? PrefixLength, string? Gateway, DateTime TakenUtc);

/// <summary>Validação do IP fixo: endereço, máscara decimal contígua e gateway na mesma rede.</summary>
public static class Ipv4Input
{
    public static IReadOnlyList<string> Validate(string? address, string? mask, string? gateway, out Ipv4Static? config)
    {
        config = null;
        var errors = new List<string>();
        if (!Ipv4Text.IsValidAddress(address))
        {
            errors.Add("Endereço IPv4 inválido.");
        }

        var prefix = PrefixFromMask(mask);
        if (prefix is null)
        {
            errors.Add("Máscara inválida. Use, por exemplo, 255.255.255.0.");
        }

        var hasGateway = !string.IsNullOrWhiteSpace(gateway);
        if (hasGateway && !Ipv4Text.IsValidAddress(gateway))
        {
            errors.Add("Gateway inválido.");
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        var ip = ToUInt(address!.Trim());
        var p = prefix!.Value;
        var netMask = p == 0 ? 0u : uint.MaxValue << (32 - p);
        if (p <= 30)
        {
            if ((ip & ~netMask) == 0)
            {
                errors.Add("Esse é o endereço da rede, não pode ser usado pelo computador.");
            }
            else if ((ip | ~netMask) == ip)
            {
                errors.Add("Esse é o endereço de broadcast da rede, não pode ser usado pelo computador.");
            }
        }

        if (hasGateway)
        {
            var gw = ToUInt(gateway!.Trim());
            if (gw == ip)
            {
                errors.Add("O gateway não pode ser o próprio endereço do computador.");
            }
            else if ((gw & netMask) != (ip & netMask))
            {
                errors.Add("O gateway precisa estar na mesma rede do endereço IPv4 (confira a máscara).");
            }
        }

        if (errors.Count == 0)
        {
            config = new Ipv4Static(address.Trim(), p, hasGateway ? gateway!.Trim() : null);
        }

        return errors;
    }

    /// <summary>Máscara decimal contígua → prefixo (255.255.255.0 → 24); nulo se inválida. Aceita de /1 a /32.</summary>
    public static int? PrefixFromMask(string? mask)
    {
        if (string.IsNullOrWhiteSpace(mask))
        {
            return null;
        }

        var parts = mask.Trim().Split('.');
        if (parts.Length != 4 || parts.Any(static x => !byte.TryParse(x, NumberStyles.None, CultureInfo.InvariantCulture, out _)))
        {
            return null;
        }

        var value = ToUInt(mask.Trim());
        var prefix = 0;
        while (prefix < 32 && (value & (1u << (31 - prefix))) != 0)
        {
            prefix++;
        }

        var expected = prefix == 0 ? 0u : uint.MaxValue << (32 - prefix);
        return value == expected && prefix > 0 ? prefix : null;
    }

    private static uint ToUInt(string dotted)
    {
        var b = dotted.Split('.').Select(static x => uint.Parse(x, CultureInfo.InvariantCulture)).ToArray();
        return (b[0] << 24) | (b[1] << 16) | (b[2] << 8) | b[3];
    }
}

/// <summary>Proxy deste usuário. <see cref="Server"/> no formato "host:porta".</summary>
public sealed record ProxyState(bool Enabled, string? Server, string? Bypass);

public static partial class ProxyInput
{
    /// <summary>Endereço (nome ou IPv4) e porta 1–65535 → "host:porta".</summary>
    public static IReadOnlyList<string> Validate(string? host, string? port, out string? server)
    {
        server = null;
        var errors = new List<string>();
        var h = host?.Trim() ?? string.Empty;
        if (h.Length == 0 || !(Ipv4Text.IsValidAddress(h) || HostName().IsMatch(h)))
        {
            errors.Add("Endereço do proxy inválido. Use um nome (proxy.empresa.local) ou um IPv4.");
        }

        if (!int.TryParse(port?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var p) || p is < 1 or > 65535)
        {
            errors.Add("Porta inválida (1 a 65535).");
        }

        if (errors.Count == 0)
        {
            server = $"{h}:{p}";
        }

        return errors;
    }

    /// <summary>Exceções separadas por ponto e vírgula, sem espaços; "&lt;local&gt;" quando pedido.</summary>
    public static string BuildBypass(string? exceptions, bool bypassLocal)
    {
        var items = (exceptions ?? string.Empty).Split([';', ',', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(static i => !i.Equals("<local>", StringComparison.OrdinalIgnoreCase)).ToList();
        if (bypassLocal)
        {
            items.Add("<local>");
        }

        return string.Join(';', items);
    }

    [GeneratedRegex(@"^(?=.{1,253}$)([A-Za-z0-9]([A-Za-z0-9-]{0,61}[A-Za-z0-9])?)(\.[A-Za-z0-9]([A-Za-z0-9-]{0,61}[A-Za-z0-9])?)*$", RegexOptions.CultureInvariant)]
    private static partial Regex HostName();
}

/// <summary>Unidade de rede mapeada para este usuário (letra → caminho UNC).</summary>
public sealed record NetworkDriveInfo(string Letter, string Path);

/// <summary>Impressora instalada.</summary>
public sealed record PrinterInfo(string Name, string Driver, string Port, bool IsDefault, bool IsConnection);

public static partial class ShareInput
{
    /// <summary>Caminho de compartilhamento \servidor\pasta (ou \servidor\impressora).</summary>
    public static string? ValidateUnc(string? path, string what)
    {
        var p = path?.Trim() ?? string.Empty;
        return Unc().IsMatch(p) ? null : $@"Caminho de {what} inválido. Use \\servidor\compartilhamento.";
    }

    public static string? ValidateLetter(string? letter, IEnumerable<string> inUse)
    {
        ArgumentNullException.ThrowIfNull(inUse);
        var l = letter?.Trim().TrimEnd(':').ToUpperInvariant() ?? string.Empty;
        if (l.Length != 1 || l[0] is < 'D' or > 'Z')
        {
            return "Escolha uma letra de D a Z.";
        }

        return inUse.Any(u => string.Equals(u.TrimEnd(':'), l, StringComparison.OrdinalIgnoreCase)) ? $"A letra {l}: já está em uso." : null;
    }

    public static string? ValidatePrinterName(string? name)
    {
        var n = name?.Trim() ?? string.Empty;
        if (n.Length == 0)
        {
            return "Informe o nome da impressora.";
        }

        return n.Length > 200 || n.IndexOfAny(['\\', ',', '!']) >= 0 ? @"Nome inválido (até 200 caracteres, sem \ , !)." : null;
    }

    /// <summary>Endereço da impressora: IPv4 ou nome de host.</summary>
    public static string? ValidatePrinterAddress(string? address)
    {
        var a = address?.Trim() ?? string.Empty;
        return Ipv4Text.IsValidAddress(a) || Host().IsMatch(a) ? null : "Endereço da impressora inválido. Use o IP (ex.: 192.168.0.50) ou o nome.";
    }

    [GeneratedRegex(@"^\\\\[^\\/:*?""<>|\s][^\\/:*?""<>|]*\\[^\\/:*?""<>|]+(\\[^\\/:*?""<>|]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex Unc();

    [GeneratedRegex(@"^[A-Za-z0-9]([A-Za-z0-9-]{0,61}[A-Za-z0-9])?(\.[A-Za-z0-9]([A-Za-z0-9-]{0,61}[A-Za-z0-9])?)*$", RegexOptions.CultureInvariant)]
    private static partial Regex Host();
}
