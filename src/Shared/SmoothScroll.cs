using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace WinForge.Shared;

/// <summary>
/// Rolagem suave pela roda do mouse nos três apps. Vale para a área rolável mais interna sob o mouse que ainda
/// pode andar naquela direção (rola por pixel); listas que rolam por item e caixas de texto ficam com o padrão.
/// </summary>
internal static class SmoothScroll
{
    private const double PixelsPerNotch = 96;
    private const double Easing = 0.22;

    private sealed class State
    {
        public double Target;
        public bool Running;
    }

    private static readonly ConditionalWeakTable<ScrollViewer, State> States = new();

    public static void Install() =>
        EventManager.RegisterClassHandler(typeof(Window), UIElement.PreviewMouseWheelEvent, new MouseWheelEventHandler(OnPreviewWheel), true);

    private static void OnPreviewWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.Handled || Keyboard.Modifiers != ModifierKeys.None || e.OriginalSource is not DependencyObject source)
        {
            return;
        }

        for (var node = source; node is not null; node = Parent(node))
        {
            if (node is TextBoxBase or Popup)
            {
                return;
            }

            if (node is ComboBox { IsDropDownOpen: true })
            {
                return;
            }

            if (node is not ScrollViewer viewer || viewer.ScrollableHeight <= 0 || viewer.VerticalScrollBarVisibility == ScrollBarVisibility.Disabled)
            {
                continue;
            }

            var state = States.GetOrCreateValue(viewer);
            var from = state.Running ? state.Target : viewer.VerticalOffset;
            var canMove = e.Delta > 0 ? from > 0.5 : from < viewer.ScrollableHeight - 0.5;
            if (!canMove)
            {
                // No limite: deixa a área de fora rolar.
                continue;
            }

            if (viewer.CanContentScroll)
            {
                // Rola por item (lista virtualizada): fica com o comportamento padrão.
                return;
            }

            e.Handled = true;
            state.Target = Math.Clamp(from - e.Delta / 120d * PixelsPerNotch, 0, viewer.ScrollableHeight);
            Start(viewer, state);
            return;
        }
    }

    private static void Start(ScrollViewer viewer, State state)
    {
        if (state.Running)
        {
            return;
        }

        state.Running = true;
        void Tick(object? s, EventArgs a)
        {
            var current = viewer.VerticalOffset;
            var target = Math.Clamp(state.Target, 0, viewer.ScrollableHeight);
            var diff = target - current;
            if (Math.Abs(diff) < 0.5 || !viewer.IsLoaded)
            {
                viewer.ScrollToVerticalOffset(target);
                state.Running = false;
                CompositionTarget.Rendering -= Tick;
                return;
            }

            viewer.ScrollToVerticalOffset(current + diff * Easing);
        }

        CompositionTarget.Rendering += Tick;
    }

    private static DependencyObject? Parent(DependencyObject node) =>
        node is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node);
}
