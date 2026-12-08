using System.Windows;
using System.Windows.Controls;
using WinForge.Core.Accounts;
using WinForge.Core.Text;

namespace WinForge.Shared;

/// <summary>
/// Filtro da caixa de texto enquanto se digita, mantendo o cursor no lugar:
/// <c>UserName</c> tira espaços, acentos e símbolos; <c>Phone</c> aplica a máscara do país em <c>Country</c> (GeoID).
/// </summary>
internal static class TextMask
{
    public static readonly DependencyProperty KindProperty = DependencyProperty.RegisterAttached(
        "Kind", typeof(string), typeof(TextMask), new PropertyMetadata(null, OnKindChanged));

    public static readonly DependencyProperty CountryProperty = DependencyProperty.RegisterAttached(
        "Country", typeof(string), typeof(TextMask), new PropertyMetadata(null, OnCountryChanged));

    public static string? GetKind(DependencyObject element) => (string?)element?.GetValue(KindProperty);

    public static void SetKind(DependencyObject element, string? value) => element?.SetValue(KindProperty, value);

    public static string? GetCountry(DependencyObject element) => (string?)element?.GetValue(CountryProperty);

    public static void SetCountry(DependencyObject element, string? value) => element?.SetValue(CountryProperty, value);

    private static void OnKindChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is TextBox box)
        {
            box.TextChanged -= OnTextChanged;
            if (e.NewValue is not null)
            {
                box.TextChanged += OnTextChanged;
                Apply(box);
            }
        }
    }

    private static void OnCountryChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is TextBox box)
        {
            Apply(box);
        }
    }

    private static void OnTextChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is TextBox box)
        {
            Apply(box);
        }
    }

    private static void Apply(TextBox box)
    {
        var text = box.Text ?? string.Empty;
        var result = GetKind(box) switch
        {
            "UserName" => AccountsValidator.SanitizeUserName(text),
            "Phone" => PhoneFormat.Format(text, GetCountry(box)),
            _ => text,
        };
        if (string.Equals(result, text, StringComparison.Ordinal))
        {
            return;
        }

        // O cursor fica depois do mesmo número de letras e dígitos que tinha antes dele.
        var kept = 0;
        for (var i = 0; i < Math.Min(box.CaretIndex, text.Length); i++)
        {
            if (char.IsLetterOrDigit(text[i]))
            {
                kept++;
            }
        }

        box.Text = result;
        var caret = 0;
        while (caret < result.Length && kept > 0)
        {
            if (char.IsLetterOrDigit(result[caret]))
            {
                kept--;
            }

            caret++;
        }

        box.CaretIndex = caret;
    }
}
