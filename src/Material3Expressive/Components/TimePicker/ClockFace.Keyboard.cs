// Portions translated from AndroidX TimePicker.kt / ClockText / ClockFace.
// Copyright 2023 The Android Open Source Project. Licensed under Apache-2.0 (LICENSE.txt).
using Avalonia.Controls;
using Avalonia.Input;

namespace Material3Expressive.Components;

internal sealed partial class ClockFace
{
    private bool _dialFocusable;
    private bool _keyboardActivation;

    internal void SetDialFocusable(bool value)
    {
        _dialFocusable = value;
        // Keyboard navigation must have the target label in the tree before Focus().
        if (_crossfade is not null) _crossfade.TargetCommitPhase = LabelCommitPhase;
        foreach (var label in _labels) label.Focusable = value;
    }

    internal void Activate()
    {
        SetDialFocusable(true);
        for (var i = 0; i < _labels.Count; i++)
            if (IsSelected(ClockValue(i)))
            {
                _labels[i].Focus(NavigationMethod.Directional);
                break;
            }
    }

    private void DialKeyDown(object? sender, KeyEventArgs e)
    {
        var index = _labels.FindIndex(label => label.IsFocused);
        if (index < 0) return;
        var delta = e.Key is Key.Right or Key.Down ? 1 : e.Key is Key.Left or Key.Up ? -1 : 0;
        if (delta != 0)
        {
            // The ordered children are the outer circle followed by the inner circle. Both
            // boundaries loop through that flattened order, independently of layout direction.
            _labels[(index + delta + _labels.Count) % _labels.Count].Focus(NavigationMethod.Directional);
            e.Handled = true;
        }
        else if (e.Key == Key.Tab)
        {
            _controller.LeaveDial(e.KeyModifiers.HasFlag(KeyModifiers.Shift));
            e.Handled = true;
        }
        else if (e.Key is Key.Enter or Key.Space)
        {
            _keyboardActivation = true;
            e.Handled = true; // ClockText activates on KeyUp and does not start a click ripple.
        }
    }

    private void DialKeyUp(object? sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Space)) return;
        var index = _labels.FindIndex(label => label.IsFocused);
        if (index < 0) return;
        // The native selector activates on KeyDown. Its KeyUp reaches the newly
        // focused label, but must not activate that label for a second time.
        if (_keyboardActivation) ActivateLabel(_labels[index], keyboard: true);
        _keyboardActivation = false;
        // Unlike pointer selection, keyboard activation never advances to minutes.
        e.Handled = true;
    }
}
