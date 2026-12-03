using System.Globalization;

namespace WinForge.Core.Localization;

/// <summary>Idioma da interface.</summary>
public enum UiLanguage
{
    Portuguese,
    English,
}

/// <summary>
/// Idioma atual da interface dos três aplicativos. Começa pelo idioma do Windows (português → Português (Brasil),
/// qualquer outro → English) e respeita a escolha salva em <c>%LOCALAPPDATA%\WinForge\language.txt</c>.
/// </summary>
public static class Localizer
{
    private static readonly Lazy<Translator> EnglishTranslator = new(LoadEnglish);

    public static UiLanguage Current { get; private set; } = UiLanguage.Portuguese;

    /// <summary>Disparado depois de trocar o idioma (a interface retraduz o que está na tela).</summary>
    public static event EventHandler? Changed;

    public static Translator English => EnglishTranslator.Value;

    public static string PreferenceFile { get; set; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinForge", "language.txt");

    /// <summary>Texto no idioma atual (o português é o original).</summary>
    public static string T(string? text) => Current == UiLanguage.English ? English.Translate(text) : text ?? string.Empty;

    /// <summary>Formata um modelo em português e traduz o resultado.</summary>
    public static string F(string template, params object?[] args) =>
        T(string.Format(CultureInfo.CurrentCulture, template, args));

    public static UiLanguage FromCulture(CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        return culture.TwoLetterISOLanguageName.Equals("pt", StringComparison.OrdinalIgnoreCase) ? UiLanguage.Portuguese : UiLanguage.English;
    }

    public static string Code(UiLanguage language) => language == UiLanguage.English ? "en" : "pt-BR";

    public static UiLanguage? Parse(string? code) => code?.Trim().ToLowerInvariant() switch
    {
        "pt-br" or "pt" => UiLanguage.Portuguese,
        "en" or "en-us" => UiLanguage.English,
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

    private static Translator LoadEnglish()
    {
        using var stream = typeof(Localizer).Assembly.GetManifestResourceStream("WinForge.Core.Localization.en.json");
        return stream is null ? new Translator(new Dictionary<string, string>()) : Translator.Load(stream);
    }
}
