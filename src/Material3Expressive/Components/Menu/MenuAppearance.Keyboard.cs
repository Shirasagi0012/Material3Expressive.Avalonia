using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Material3Expressive.Components;

public static partial class MenuAppearance
{
    /// <summary>Use an unmodified, unhandled F10 to toggle this window's menu bar.</summary>
    public static readonly AttachedProperty<bool> ActivateOnF10Property =
        AvaloniaProperty.RegisterAttached<Menu, bool>("ActivateOnF10", typeof(MenuAppearance));
    public static bool GetActivateOnF10(Menu menu) => menu.GetValue(ActivateOnF10Property);
    public static void SetActivateOnF10(Menu menu, bool value) => menu.SetValue(ActivateOnF10Property, value);

    private static readonly AttachedProperty<Action?> DisconnectF10Property =
        AvaloniaProperty.RegisterAttached<Menu, Action?>("DisconnectF10", typeof(MenuAppearance));

    private static void UpdateF10Activation(Menu menu, AvaloniaPropertyChangedEventArgs args)
    {
        if (GetActivateOnF10(menu))
        {
            menu.AttachedToVisualTree += AttachF10;
            menu.DetachedFromVisualTree += DetachF10;
            if (menu.IsAttachedToVisualTree()) AttachF10(menu, null);
        }
        else
        {
            menu.AttachedToVisualTree -= AttachF10;
            menu.DetachedFromVisualTree -= DetachF10;
            DetachF10(menu, null);
        }
    }

    private static void DetachF10(object? sender, VisualTreeAttachmentEventArgs? args)
    {
        var menu = (Menu)sender!;
        menu.GetValue(DisconnectF10Property)?.Invoke();
        menu.ClearValue(DisconnectF10Property);
    }

    private static void AttachF10(object? sender, VisualTreeAttachmentEventArgs? args)
    {
        var menu = (Menu)sender!;
        if (menu.GetValue(DisconnectF10Property) is not null || TopLevel.GetTopLevel(menu) is not { } window) return;
        var armed = false;
        IInputElement? previous = null;
        IDisposable? markers = null;
        window.AddHandler(InputElement.KeyDownEvent, Down, RoutingStrategies.Bubble, true);
        window.AddHandler(InputElement.KeyUpEvent, Up, RoutingStrategies.Bubble, true);
        menu.Closed += Closed;
        menu.SetValue(DisconnectF10Property, () =>
        {
            window.RemoveHandler(InputElement.KeyDownEvent, Down);
            window.RemoveHandler(InputElement.KeyUpEvent, Up);
            menu.Closed -= Closed;
            markers?.Dispose();
        });

        // Match Alt's release timing. Native key bindings and focused controls
        // have already seen the down event. Keep Shift+F10 for context menus.
        bool Eligible(KeyEventArgs e) => e is { Handled: false, Key: Key.F10, KeyModifiers: KeyModifiers.None }
            && menu.IsEffectivelyEnabled && menu.IsEffectivelyVisible && menu.ItemCount > 0
            && e.Source is Visual source && source.FindAncestorOfType<OverlayPopupHost>() == menu.FindAncestorOfType<OverlayPopupHost>();

        void Down(object? sender, KeyEventArgs e)
        {
            armed = Eligible(e);
            if (armed) e.Handled = true;
        }

        void Up(object? sender, KeyEventArgs e)
        {
            if (e.Key != Key.F10) return;
            var toggle = armed && Eligible(e);
            armed = false;
            if (!toggle) return;
            e.Handled = true;
            if (menu.IsOpen) menu.Close();
            else
            {
                previous = window.FocusManager?.GetFocusedElement();
                markers = menu.SetValue(AccessText.ShowAccessKeyProperty, true, BindingPriority.StyleTrigger);
                menu.Open();
            }
        }

        void Closed(object? sender, RoutedEventArgs e)
        {
            if (e.Source != menu || markers is null) return;
            markers.Dispose();
            markers = null;
            var restore = previous;
            previous = null;
            if (restore is Visual visual && TopLevel.GetTopLevel(visual) == window
                && (menu.IsKeyboardFocusWithin || window.FocusManager?.GetFocusedElement() is null))
                restore.Focus();
        }
    }
}
