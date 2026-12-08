using System.Globalization;
using System.Text.RegularExpressions;
using WinForge.Core.Localization;

namespace WinForge.Core.Tests.Localization;

public class TranslatorTests
{
    private static readonly Translator Sample = new(new Dictionary<string, string>
    {
        ["Salvar"] = "Save",
        ["Aplicativos na fila: {0} ({1})"] = "Apps in the queue: {0} ({1})",
        ["{0} de {1} marcados"] = "{0} of {1} selected",
        ["Ativado"] = "Enabled",
        ["Domínio {0}"] = "Domain {0}",
    });

    [Theory]
    [InlineData("Salvar", "Save")]
    [InlineData("Aplicativos na fila: 3 (1,2 GB)", "Apps in the queue: 3 (1,2 GB)")]
    [InlineData("2 de 10 marcados", "2 of 10 selected")]
    [InlineData("Salvar:", "Save:")]
    [InlineData("  Ativado  ", "  Enabled  ")]
    [InlineData("Ativado · Salvar", "Enabled · Save")]
    [InlineData("Domínio Ativado", "Domain Enabled")]
    [InlineData("Sem tradução", "Sem tradução")]
    [InlineData("C:\\Pasta\\arquivo.iso", "C:\\Pasta\\arquivo.iso")]
    [InlineData("", "")]
    public void Translate_Cases(string pt, string en) => Assert.Equal(en, Sample.Translate(pt));

    [Fact]
    public void Localizer_EnglishDictionary_LoadsAndTranslatesUi()
    {
        var en = Localizer.English;
        Assert.True(en.Count > 1000);
        Assert.Equal("Build ISO", en.Translate("Gerar ISO"));
        Assert.Equal("Brazilian Portuguese", en.Translate("Português (Brasil)"));
        Assert.Equal("English", en.Translate("Inglês"));
        Assert.Equal("Feedback Hub", en.Translate("Hub de Comentários"));
        Assert.Equal("Apps in the queue: 2 (10 MB)", en.Translate("Aplicativos na fila: 2 (10 MB)"));
        Assert.Equal("07:40:11  ✓ Restore point: Created at 07:40, before you restore drivers",
            en.Translate("07:40:11  ✓ Ponto de restauração: Criado às 07:40, antes de restaurar drivers"));
    }

    [Theory]
    [InlineData("12:30:05  → Instalando Google Chrome…", "12:30:05  → Installing Google Chrome…")]
    [InlineData("3 instalados", "3 installed")]
    [InlineData("1 instalado", "1 installed")]
    [InlineData("Simulado: usuário ana criado", "Simulated: user ana created")]
    [InlineData("Simulado: usuário ana criado como administrador.", "Simulated: user ana created as administrator.")]
    [InlineData("Nome do computador: aleatório", "Computer name: random")]
    [InlineData("2 atualizações disponíveis · última instalada em 26/11/2026 · reinício pendente", "2 updates available · last installed on 26/11/2026 · restart pending")]
    [InlineData("A ISO está num disco removível (E:). Recomendado copiá-la para o PC antes: esse disco não poderá ser usado para criar o pendrive de instalação. Copiar a ISO para uma pasta do PC agora?", "The ISO is on a removable drive (E:). Copying it to the PC first is recommended: that drive can't be used to create the installation USB drive. Copy the ISO to a folder on the PC now?")]
    [InlineData("TPM: Ativado\r\nInicialização segura: Ativada", "TPM: Activated\r\nSecure Boot: Enabled")]
    [InlineData("20:06:50  → Instalando Vulkan Runtimes…\r\n20:06:50  ✓ Vulkan Runtimes instalado\r\n", "20:06:50  → Installing Vulkan Runtimes…\r\n20:06:50  ✓ Vulkan Runtimes installed\r\n")]
    public void English_LogsPluralsAndNestedValues(string pt, string en) =>
        Assert.Equal(en, Localizer.English.Translate(pt));

    [Fact]
    public void Localizer_SpanishDictionary_LoadsAndTranslatesUi()
    {
        var es = Localizer.Spanish;
        Assert.True(es.Count > 1000);
        Assert.Equal("Generar ISO", es.Translate("Gerar ISO"));
        Assert.Equal("Aplicaciones en la cola: 2 (10 MB)", es.Translate("Aplicativos na fila: 2 (10 MB)"));
        Assert.Equal("12:30:05  → Instalando Google Chrome…", es.Translate("12:30:05  → Instalando Google Chrome…"));
    }

    /// <summary>O espanhol cobre exatamente os mesmos textos que o inglês.</summary>
    [Fact]
    public void SpanishDictionary_SameKeysAsEnglish()
    {
        var en = ReadDictionary("en");
        var es = ReadDictionary("es");
        Assert.Empty(en.Keys.Except(es.Keys));
        Assert.Empty(es.Keys.Except(en.Keys));
    }

    [Theory]
    [InlineData("es", UiLanguage.Spanish)]
    [InlineData("es-MX", UiLanguage.Spanish)]
    [InlineData("en", UiLanguage.English)]
    [InlineData("pt-BR", UiLanguage.Portuguese)]
    public void Parse_CodeRoundTrips(string code, UiLanguage expected)
    {
        Assert.Equal(expected, Localizer.Parse(code));
        Assert.Equal(expected, Localizer.Parse(Localizer.Code(expected)));
    }

    private static Dictionary<string, string> ReadDictionary(string code)
    {
        using var stream = typeof(Localizer).Assembly.GetManifestResourceStream($"WinForge.Core.Localization.{code}.json")!;
        return System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!;
    }

    /// <summary>Cada {n} do original aparece na tradução (nada de valor perdido ou índice inventado).</summary>
    [Theory]
    [InlineData("en")]
    [InlineData("es")]
    public void Dictionary_PlaceholdersMatch(string code)
    {
        using var stream = typeof(Localizer).Assembly.GetManifestResourceStream($"WinForge.Core.Localization.{code}.json")!;
        var entries = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!;
        foreach (var (pt, en) in entries)
        {
            var a = Regex.Matches(pt, @"\{\d+\}").Select(static m => m.Value).Order().ToList();
            var b = Regex.Matches(en, @"\{\d+\}").Select(static m => m.Value).Order().ToList();
            Assert.True(a.SequenceEqual(b), $"{pt} → {en}");
            Assert.False(string.IsNullOrWhiteSpace(en), pt);
        }
    }

    [Theory]
    [InlineData("pt-BR", UiLanguage.Portuguese)]
    [InlineData("pt-PT", UiLanguage.Portuguese)]
    [InlineData("en-US", UiLanguage.English)]
    [InlineData("es-ES", UiLanguage.Spanish)]
    [InlineData("es-MX", UiLanguage.Spanish)]
    [InlineData("fr-FR", UiLanguage.English)]
    public void FromCulture_PortugueseSpanishOrEnglish(string culture, UiLanguage expected) =>
        Assert.Equal(expected, Localizer.FromCulture(CultureInfo.GetCultureInfo(culture)));

    [Fact]
    public void Startup_SavedChoiceWins()
    {
        var old = Localizer.PreferenceFile;
        var file = Path.Combine(Path.GetTempPath(), "wf-lang-" + Guid.NewGuid().ToString("N")[..8] + ".txt");
        try
        {
            Localizer.PreferenceFile = file;
            File.WriteAllText(file, "en");
            Assert.Equal(UiLanguage.English, Localizer.Startup());
            File.WriteAllText(file, "pt-BR");
            Assert.Equal(UiLanguage.Portuguese, Localizer.Startup());
            File.WriteAllText(file, "es");
            Assert.Equal(UiLanguage.Spanish, Localizer.Startup());
        }
        finally
        {
            Localizer.PreferenceFile = old;
            File.Delete(file);
        }
    }
}
