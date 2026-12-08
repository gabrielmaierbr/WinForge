using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Wpf.Ui.Controls;

namespace WinForge.Shared;

/// <summary>
/// Ícone de alerta (amarelo) ao lado de uma opção: o texto do alerta aparece ao passar o mouse.
/// Igual nos três apps; substitui as frases de risco embaixo das opções.
/// </summary>
internal sealed class WarnIcon : Border
{
    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(nameof(Text), typeof(string), typeof(WarnIcon), new PropertyMetadata(null, OnTextChanged));

    public WarnIcon()
    {
        Background = Brushes.Transparent;
        Margin = new Thickness(6, 0, 0, 0);
        Padding = new Thickness(2);
        VerticalAlignment = VerticalAlignment.Center;
        Cursor = System.Windows.Input.Cursors.Help;
        ToolTipService.SetInitialShowDelay(this, 150);
        ToolTipService.SetShowDuration(this, 30000);
        var icon = new SymbolIcon { Symbol = SymbolRegular.Warning24, FontSize = 14 };
        icon.SetResourceReference(SymbolIcon.ForegroundProperty, "SystemFillColorCautionBrush");
        Child = icon;
    }

    public string? Text
    {
        get => (string?)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    private static void OnTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((WarnIcon)d).ToolTip = e.NewValue as string;
}
