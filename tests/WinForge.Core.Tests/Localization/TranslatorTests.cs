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
    }

    [Theory]
    [InlineData("12:30:05  → Instalando Google Chrome…", "12:30:05  → Installing Google Chrome…")]
    [InlineData("3 instalados", "3 installed")]
    [InlineData("1 instalado", "1 installed")]
    [InlineData("Simulado: usuário ana criado", "Simulated: user ana created")]
    [InlineData("Simulado: usuário ana criado como administrador.", "Simulated: user ana created as administrator.")]
    [InlineData("Nome do computador: aleatório", "Computer name: random")]
    [InlineData("TPM: Ativado\r\nInicialização segura: Ativada", "TPM: Activated\r\nSecure Boot: Enabled")]
    [InlineData("20:06:50  → Instalando Vulkan Runtimes…\r\n20:06:50  ✓ Vulkan Runtimes instalado\r\n", "20:06:50  → Installing Vulkan Runtimes…\r\n20:06:50  ✓ Vulkan Runtimes installed\r\n")]
    public void English_LogsPluralsAndNestedValues(string pt, string en) =>
        Assert.Equal(en, Localizer.English.Translate(pt));

    /// <summary>Cada {n} do original aparece na tradução (nada de valor perdido ou índice inventado).</summary>
    [Fact]
    public void EnglishDictionary_PlaceholdersMatch()
    {
        using var stream = typeof(Localizer).Assembly.GetManifestResourceStream("WinForge.Core.Localization.en.json")!;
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
    [InlineData("es-ES", UiLanguage.English)]
    public void FromCulture_PortugueseOrEnglish(string culture, UiLanguage expected) =>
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
        }
        finally
        {
            Localizer.PreferenceFile = old;
            File.Delete(file);
        }
    }
}
