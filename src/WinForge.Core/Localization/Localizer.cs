using System.Globalization;

namespace WinForge.Core.Localization;

/// <summary>Idioma da interface.</summary>
public enum UiLanguage
{
    Portuguese,
    English,
    Spanish,
}

/// <summary>
/// Idioma atual da interface dos três aplicativos. Começa pelo idioma do Windows (português → Português (Brasil),
/// espanhol → Español, qualquer outro → English) e respeita a escolha salva em <c>%LOCALAPPDATA%\WinForge\language.txt</c>.
/// </summary>
public static class Localizer
{
    private static readonly Lazy<Translator> EnglishTranslator = new(() => LoadDictionary("en"));
    private static readonly Lazy<Translator> SpanishTranslator = new(() => LoadDictionary("es"));

    public static UiLanguage Current { get; private set; } = UiLanguage.Portuguese;

    /// <summary>Disparado depois de trocar o idioma (a interface retraduz o que está na tela).</summary>
    public static event EventHandler? Changed;

    public static Translator English => EnglishTranslator.Value;

    public static Translator Spanish => SpanishTranslator.Value;

    public static string PreferenceFile { get; set; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinForge", "language.txt");

    /// <summary>Texto no idioma atual (o português é o original).</summary>
    public static string T(string? text) => Current switch
    {
        UiLanguage.English => English.Translate(text),
        UiLanguage.Spanish => Spanish.Translate(text),
        _ => text ?? string.Empty,
    };

    /// <summary>Formata um modelo em português e traduz o resultado.</summary>
    public static string F(string template, params object?[] args) =>
        T(string.Format(CultureInfo.CurrentCulture, template, args));

    public static UiLanguage FromCulture(CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        return culture.TwoLetterISOLanguageName.ToLowerInvariant() switch
        {
            "pt" => UiLanguage.Portuguese,
            "es" => UiLanguage.Spanish,
            _ => UiLanguage.English,
        };
    }

    public static string Code(UiLanguage language) => language switch
    {
        UiLanguage.English => "en",
        UiLanguage.Spanish => "es",
        _ => "pt-BR",
    };

    public static UiLanguage? Parse(string? code) => code?.Trim().ToLowerInvariant() switch
    {
        "pt-br" or "pt" => UiLanguage.Portuguese,
        "en" or "en-us" => UiLanguage.English,
        "es" or "es-es" or "es-419" or "es-mx" => UiLanguage.Spanish,
        _ => null,
    };

    /// <summary>Escolha salva ou, sem ela, o idioma do Windows.</summary>
    public static UiLanguage Startup()
    {
        try
        {
            if (File.Exists(PreferenceFile) && Parse(File.ReadAllText(PreferenceFile)) is { } saved)
            {
                return saved;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }

        return FromCulture(CultureInfo.CurrentUICulture);
    }

    /// <summary>Usa o idioma sem salvar (início do aplicativo).</summary>
    public static void Use(UiLanguage language)
    {
        if (Current == language)
        {
            return;
        }

        Current = language;
        Changed?.Invoke(null, EventArgs.Empty);
    }

    /// <summary>Escolha do usuário: usa e salva para as próximas aberturas.</summary>
    public static void Choose(UiLanguage language)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PreferenceFile)!);
            File.WriteAllText(PreferenceFile, Code(language));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }

        Use(language);
    }

    private static Translator LoadDictionary(string code)
    {
        using var stream = typeof(Localizer).Assembly.GetManifestResourceStream($"WinForge.Core.Localization.{code}.json");
        return stream is null ? new Translator(new Dictionary<string, string>()) : Translator.Load(stream);
    }
}
