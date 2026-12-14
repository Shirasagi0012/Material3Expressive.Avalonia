using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ComposeAnimation.Runtime;
using Material3Expressive.Foundation.Overlays;

namespace Material3Expressive.Components;

public partial class TooltipBox
{
    private bool _receivedKeyboardFocus;
    private Control? _actionAnchor;

    private void ConnectKeyboardInput()
    {
        AddHandler(GotFocusEvent, OnAnchorFocused, RoutingStrategies.Bubble, true);
        AddHandler(LostFocusEvent, OnFocusLost, RoutingStrategies.Bubble, true);
        AddHandler(KeyDownEvent, OnAnchorKey, RoutingStrategies.Tunnel);
        // An overlay is a sibling of the window content. It must not appear a second
        // time in window traversal after the anchor's explicit Tab entry.
        KeyboardNavigation.SetTabNavigation(_layer, KeyboardNavigationMode.None);
        _layer.AddHandler(KeyDownEvent, OnActionKey, RoutingStrategies.Bubble);
        _layer.AddHandler(LostFocusEvent, OnFocusLost, RoutingStrategies.Bubble, true);
        _layer.Loaded += (_, _) =>
        {
            if (_actionAnchor is not null && !_layer.IsKeyboardFocusWithin) FocusFirstAction();
        };
    }

    private void OnAnchorFocused(object? sender, RoutedEventArgs e)
    {
        if (!EnableUserInput || e.Source == _actionAnchor || _layer.IsKeyboardFocusWithin) return;
        _receivedKeyboardFocus = true;
        ShowFromInput(MutatePriority.PreventUserInput);
    }

    private void OnFocusLost(object? sender, RoutedEventArgs e)
    {
        var state = _activeState;
        Dispatcher.UIThread.Post(() =>
        {
            if (state != _activeState || IsKeyboardFocusWithin || _layer.IsKeyboardFocusWithin) return;
            _actionAnchor = null;
            if (EnableUserInput && _receivedKeyboardFocus && state is { IsVisible: true })
            {
                _receivedKeyboardFocus = false;
                state.Dismiss();
            }
        });
    }

    private void OnAnchorKey(object? sender, KeyEventArgs e)
    {
        if (!State.Transition.TargetState || _layer.IsKeyboardFocusWithin) return;
        if (HasAction && e.Key == Key.Tab && e.KeyModifiers == KeyModifiers.None &&
            _topLevel?.FocusManager?.GetFocusedElement() is Control anchor && this.IsVisualAncestorOf(anchor))
        {
            // BasicTooltip.kt requests focus on Tab. The target can be set a frame
            // before the popup exists. Only honor that request while the anchor owns focus.
            _actionAnchor = anchor;
            e.Handled = !_layer.IsLoaded || FocusFirstAction();
        }
        else if (EnableUserInput && e.Key == Key.Escape)
        {
            _receivedKeyboardFocus = false;
            State.Dismiss();
            e.Handled = true;
        }
    }

    private bool FocusFirstAction()
    {
        if (_actionAnchor is { } anchor && anchor == _topLevel?.FocusManager?.GetFocusedElement() &&
            OverlayFocus.TabStops(_layer).FirstOrDefault()?.Focus(NavigationMethod.Tab) == true) return true;
        _actionAnchor = null;
        return false;
    }

    private void OnActionKey(object? sender, KeyEventArgs e)
    {
        if (!HasAction || !State.Transition.TargetState) return;
        if (e.Key == Key.Escape)
        {
            _receivedKeyboardFocus = false;
            State.Dismiss();
            e.Handled = true;
        }
        else if (e.Key == Key.Tab && e.KeyModifiers is KeyModifiers.None or KeyModifiers.Shift)
        {
            var stops = OverlayFocus.TabStops(_layer);
            var backwards = e.KeyModifiers == KeyModifiers.Shift;
            var index = Array.IndexOf(stops, _topLevel?.FocusManager?.GetFocusedElement()) + (backwards ? -1 : 1);
            if ((uint)index < stops.Length)
                e.Handled = stops[index].Focus(NavigationMethod.Tab, e.KeyModifiers);
            else
            {
                // On forward exit let the window continue its native Tab search from
                // the restored anchor. Shift+Tab stops on the anchor itself.
                RestoreActionFocus();
                e.Handled = backwards;
            }
        }
    }

    private void OnActionTargetChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(State.Transition.TargetState) && !State.Transition.TargetState)
            RestoreActionFocus();
    }

    private void RestoreActionFocus()
    {
        if (_actionAnchor is { IsEffectivelyVisible: true, IsEffectivelyEnabled: true } anchor &&
            _layer.IsKeyboardFocusWithin && _topLevel is not null && this.IsVisualAncestorOf(anchor))
            anchor.Focus(NavigationMethod.Tab);
        _actionAnchor = null;
    }
}
