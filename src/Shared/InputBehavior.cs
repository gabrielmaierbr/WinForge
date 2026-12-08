using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace WinForge.Shared;

/// <summary>
/// Comportamentos de entrada comuns aos três apps:
/// a roda do mouse sobre uma lista suspensa fechada rola a página em vez de trocar a opção,
/// e clicar em área vazia tira o foco da caixa de texto ou lista anterior.
/// </summary>
internal static class InputBehavior
{
    private static bool _installed;

    public static void Install()
    {
        if (_installed)
        {
            return;
        }

        _installed = true;
        SmoothScroll.Install();
        EventManager.RegisterClassHandler(typeof(ComboBox), UIElement.PreviewMouseWheelEvent, new MouseWheelEventHandler(OnComboWheel));
        EventManager.RegisterClassHandler(typeof(Window), UIElement.PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler(OnWindowMouseDown));
    }

    /// <summary>Com a lista fechada, a roda vai para quem está em volta (a página rola) e a opção não muda.</summary>
    private static void OnComboWheel(object sender, MouseWheelEventArgs e)
    {
        if (sender is not ComboBox combo || combo.IsDropDownOpen)
        {
            return;
        }

        e.Handled = true;
        if (VisualTreeHelper.GetParent(combo) is UIElement parent)
        {
            parent.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = UIElement.MouseWheelEvent, Source = combo });
        }
    }

    /// <summary>
    /// Clique em área vazia (fora de campos, listas e botões) tira o foco do controle anterior,
    /// como nos apps do Windows: a caixa de texto ou a lista deixa de ficar destacada.
    /// </summary>
    private static void OnWindowMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Window window)
        {
            return;
        }

        for (var node = e.OriginalSource as DependencyObject; node is not null; node = TreeParent(node))
        {
            if (node is TextBoxBase or PasswordBox or ButtonBase or Selector or ListBoxItem or ComboBoxItem or ScrollBar or Thumb or Slider)
            {
                return;
            }
        }

        if (Keyboard.FocusedElement is DependencyObject focused && window.IsAncestorOf(focused))
        {
            FocusManager.SetFocusedElement(window, window);
            Keyboard.ClearFocus();
        }
    }

    private static DependencyObject? TreeParent(DependencyObject node) =>
        node is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node);
}
