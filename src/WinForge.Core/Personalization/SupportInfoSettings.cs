namespace WinForge.Core.Personalization;

/// <summary>
/// Informações OEM mostradas no Windows instalado (Configurações › Sistema › Sobre › Suporte), pela chave
/// <c>OEMInformation</c>. Desligado por padrão (Preserve). Sem logo: o Windows 11 não exibe.
/// </summary>
public sealed record SupportInfoSettings
{
    public static SupportInfoSettings None { get; } = new();

    public bool Apply { get; init; }

    /// <summary>Empresa de suporte (campo "Fabricante" do Windows).</summary>
    public string? Manufacturer { get; init; }

    public string? Phone { get; init; }

    public string? Hours { get; init; }

    public string? Url { get; init; }

    /// <summary>Há algo para gravar: ligado e pelo menos um campo preenchido.</summary>
    public bool HasData => Apply && (Filled(Manufacturer) || Filled(Phone) || Filled(Hours) || Filled(Url));

    private static bool Filled(string? value) => !string.IsNullOrWhiteSpace(value);
}

public static class SupportInfoRules
{
    public const int MaxLength = 128;

    /// <summary>Problemas nos campos (vazio quando está tudo certo). Campos vazios são permitidos.</summary>
    public static IReadOnlyList<string> Validate(SupportInfoSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var problems = new List<string>();
        if (!settings.Apply)
        {
            return problems;
        }

        Check(settings.Manufacturer, "Empresa suporte", problems);
        Check(settings.Phone, "Telefone", problems);
        Check(settings.Hours, "Horário de atendimento", problems);
        Check(settings.Url, "Site", problems);
        if (!string.IsNullOrWhiteSpace(settings.Url) && NormalizeUrl(settings.Url) is null)
        {
            problems.Add("Site inválido. Use o endereço completo (ex.: https://minhaempresa.com.br).");
        }

        if (!settings.HasData)
        {
            problems.Add("Preencha pelo menos uma informação OEM.");
        }

        return problems;
    }

    /// <summary>http(s) absoluto; sem esquema, assume https. Nulo quando não é um endereço válido.</summary>
    public static string? NormalizeUrl(string? url)
    {
        var text = url?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        if (!text.Contains("://", StringComparison.Ordinal))
        {
            text = "https://" + text;
        }

        return Uri.TryCreate(text, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            && uri.Host.Contains('.', StringComparison.Ordinal) && text.Length <= MaxLength
            ? uri.ToString()
            : null;
    }

    private static void Check(string? value, string field, List<string> problems)
    {
        if (value is null)
        {
            return;
        }

        if (value.Length > MaxLength)
        {
            problems.Add($"{field}: até {MaxLength} caracteres.");
        }
        else if (value.Any(char.IsControl))
        {
            problems.Add($"{field}: sem quebras de linha nem caracteres de controle.");
        }
    }
}
