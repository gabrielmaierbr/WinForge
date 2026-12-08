using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.IO;
using System.Windows.Documents;
using WinForge.Core.Localization;

namespace WinForge.Shared;

/// <summary>
/// Traduz na exibição: todo <see cref="TextBlock"/> (rótulos, botões, dicas, diálogos, toasts, itens de lista) passa
/// pelo <see cref="Localizer"/> ao aparecer e sempre que o texto muda. Guarda o original para voltar ao português
/// ou trocar de idioma sem reiniciar. Bindings continuam valendo (SetCurrentValue).
/// </summary>
internal static class UiText
{
    /// <summary>Marque <c>UiText.Skip="True"</c> onde o texto é dado do usuário e não deve ser traduzido.</summary>
    public static readonly DependencyProperty SkipProperty =
        DependencyProperty.RegisterAttached("Skip", typeof(bool), typeof(UiText), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));

    private static readonly DependencyProperty OriginalProperty =
        DependencyProperty.RegisterAttached("Original", typeof(string), typeof(UiText));

    private static readonly DependencyProperty ShownProperty =
        DependencyProperty.RegisterAttached("Shown", typeof(string), typeof(UiText));

    private static readonly DependencyPropertyDescriptor TextDescriptor =
        DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty, typeof(TextBlock));

    private static readonly List<WeakReference<FrameworkElement>> Live = [];
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<FrameworkElement, object> Known = [];
    private static bool _installed;
    private static bool _applying;

    public static bool GetSkip(DependencyObject element) => (bool)element.GetValue(SkipProperty);

    public static void SetSkip(DependencyObject element, bool value) => element.SetValue(SkipProperty, value);

    /// <summary>Liga a tradução para o aplicativo inteiro, no idioma salvo ou do Windows.</summary>
    public static void Install()
    {
        if (_installed)
        {
            return;
        }

        _installed = true;
        ChildEnvironment.Prepare();
        // --lang en|es|pt (prints do site): idioma só nesta abertura, sem salvar a preferência.
        Localizer.Use(Localizer.Parse(LaunchArgs.Value("--lang")) ?? Localizer.Startup());
        // O Loaded só chega a quem tem handler na instância; o SizeChanged chega a todo TextBlock no primeiro layout
        // (inclusive dentro de templates, dicas e menus).
        EventManager.RegisterClassHandler(typeof(TextBlock), FrameworkElement.SizeChangedEvent, new SizeChangedEventHandler(OnFirstLayout));
        // Caixas só de leitura (log da fila) também mostram texto do programa.
        EventManager.RegisterClassHandler(typeof(TextBox), FrameworkElement.SizeChangedEvent, new SizeChangedEventHandler(OnFirstLayoutBox));
        Localizer.Changed += (_, _) => RefreshAll();
    }

    private static void OnFirstLayout(object sender, SizeChangedEventArgs e)
    {
        if (sender is not TextBlock block)
        {
            return;
        }

        lock (Live)
        {
            if (Known.TryGetValue(block, out _))
            {
                return;
            }

            Known.Add(block, Live);
            Live.Add(new WeakReference<FrameworkElement>(block));
        }

        // Acompanha mudanças de texto enquanto o elemento está na tela (sem segurar quem saiu dela).
        TextDescriptor.AddValueChanged(block, OnTextChanged);
        block.Unloaded += static (s, _) => TextDescriptor.RemoveValueChanged((TextBlock)s, OnTextChanged);
        block.Loaded += static (s, _) =>
        {
            var b = (TextBlock)s;
            TextDescriptor.RemoveValueChanged(b, OnTextChanged);
            TextDescriptor.AddValueChanged(b, OnTextChanged);
            Apply(b);
        };
        Apply(block);
    }

    private static void OnFirstLayoutBox(object sender, SizeChangedEventArgs e)
    {
        if (sender is not TextBox box || !box.IsReadOnly)
        {
            return;
        }

        lock (Live)
        {
            if (Known.TryGetValue(box, out _))
            {
                return;
            }

            Known.Add(box, Live);
            Live.Add(new WeakReference<FrameworkElement>(box));
        }

        box.TextChanged += static (s, _) =>
        {
            if (!_applying)
            {
                ApplyBox((TextBox)s);
            }
        };
        ApplyBox(box);
    }

    private static void ApplyBox(TextBox box)
    {
        if (!GetSkip(box))
        {
            var caret = box.CaretIndex;
            Apply(box, TextBox.TextProperty);
            box.CaretIndex = Math.Min(caret, box.Text.Length);
        }
    }

    private static void OnTextChanged(object? sender, EventArgs e)
    {
        if (!_applying && sender is TextBlock block)
        {
            Apply(block);
        }
    }

    private static void Apply(TextBlock block)
    {
        if (GetSkip(block))
        {
            return;
        }

        if (block.Inlines.Count > 1 || (block.Inlines.FirstInline is { } first && first is not Run))
        {
            foreach (var run in Runs(block.Inlines).ToList())
            {
                Apply(run, Run.TextProperty);
            }

            return;
        }

        Apply(block, TextBlock.TextProperty);
    }

    private static void Apply(DependencyObject element, DependencyProperty property)
    {
        var current = (string?)element.GetValue(property) ?? string.Empty;
        var shown = (string?)element.GetValue(ShownProperty);
        string source;
        if (shown is not null && string.Equals(current, shown, StringComparison.Ordinal))
        {
            // O que está na tela é a nossa tradução: parte do original guardado.
            source = (string?)element.GetValue(OriginalProperty) ?? current;
        }
        else
        {
            source = current;
            element.SetValue(OriginalProperty, source);
        }

        var translated = Localizer.T(source);
        if (MissingLog is not null && Localizer.Current != UiLanguage.Portuguese && string.Equals(translated, source, StringComparison.Ordinal) && LooksPortuguese(source))
        {
            try
            {
                File.AppendAllText(MissingLog, source.Replace("\n", "\\n", StringComparison.Ordinal) + Environment.NewLine);
            }
            catch (IOException)
            {
            }
        }

        element.SetValue(ShownProperty, translated);
        if (!string.Equals(current, translated, StringComparison.Ordinal))
        {
            _applying = true;
            try
            {
                element.SetCurrentValue(property, translated);
            }
            finally
            {
                _applying = false;
            }
        }
    }

    /// <summary>Diagnóstico: com WINFORGE_L10N_LOG definida, anota textos exibidos sem tradução.</summary>
    private static readonly string? MissingLog = Environment.GetEnvironmentVariable("WINFORGE_L10N_LOG");

    private static bool LooksPortuguese(string text) =>
        text.Any(static c => "ãõçáéíóúâêôàÃÕÇÁÉÍÓÚ".Contains(c, StringComparison.Ordinal))
        || System.Text.RegularExpressions.Regex.IsMatch(text, @"\b(de|do|da|não|para|com|que|os|as|um|uma|ou|em|no|na|se|por|sem|mais)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    private static IEnumerable<Run> Runs(InlineCollection inlines)
    {
        foreach (var inline in inlines)
        {
            switch (inline)
            {
                case Run run:
                    yield return run;
                    break;
                case Span span:
                    foreach (var inner in Runs(span.Inlines))
                    {
                        yield return inner;
                    }

                    break;
            }
        }
    }

    private static void RefreshAll()
    {
        List<FrameworkElement> blocks = [];
        lock (Live)
        {
            Live.RemoveAll(w => !w.TryGetTarget(out _));
            foreach (var w in Live)
            {
                if (w.TryGetTarget(out var b))
                {
                    blocks.Add(b);
                }
            }
        }

        foreach (var element in blocks)
        {
            switch (element)
            {
                case TextBlock block:
                    Apply(block);
                    break;
                case TextBox box:
                    ApplyBox(box);
                    break;
            }
        }
    }
}
