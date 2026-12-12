using System;
using Avalonia.Controls;
using Avalonia.Input;

namespace Material3Expressive.Foundation.Interaction;

// Kept on the individual Button, independent of MaterialInteractionController's feedback.
// These selectable items track the first key only. ClickableSurface supports concurrent keys.
internal struct SelectableKeyActivation
{
    private Key? _key;
    internal bool SuppressClick { get; private set; }

    internal void Cancel() => _key = null;

    internal void KeyDown(Button owner, KeyEventArgs e, Action<KeyEventArgs> baseKeyDown)
    {
        if (e.Key is not (Key.Space or Key.Enter) || !owner.IsFocused || !owner.IsEffectivelyEnabled)
        {
            baseKeyDown(e);
            return;
        }

        _key ??= e.Key;
        ForwardSpace(owner, e, baseKeyDown);
    }

    internal void KeyUp(Button owner, KeyEventArgs e, Action<KeyEventArgs> baseKeyUp, Action click)
    {
        if (e.Key is not (Key.Space or Key.Enter))
        {
            baseKeyUp(e);
            return;
        }

        var invoke = _key == e.Key && owner.IsFocused && owner.IsEffectivelyEnabled;
        _key = null;
        ForwardSpace(owner, e, baseKeyUp);
        if (invoke) click();
    }

    // Button normally clicks on Enter down. Forward Space to maintain its read-only IsPressed,
    // suppressing native clicks in both ClickModes until the matching physical key is released.
    private void ForwardSpace(Button owner, KeyEventArgs e, Action<KeyEventArgs> forward)
    {
        SuppressClick = true;
        try { forward(new KeyEventArgs { Key = Key.Space, KeyModifiers = e.KeyModifiers, Source = owner }); }
        finally { SuppressClick = false; }
        e.Handled = true;
    }
}
