using System;
using Avalonia.Controls;
using Avalonia.Input;

namespace Material3Expressive.Foundation.Interaction;

// Kept on the individual Button, independent of MaterialInteractionController's feedback.
// AbstractClickableNode.currentKeyPressInteractions tracks every held activation
// key. Button.IsPressed is the aggregate, OnClick belongs to each matching pair.
internal struct SelectableKeyActivation
{
    private HashSet<Key>? _keys;
    internal bool IsActive => _keys is { Count: > 0 };
    internal bool SuppressClick { get; private set; }

    internal void Cancel() => _keys?.Clear();

    internal void KeyDown(Button owner, KeyEventArgs e, Action<KeyEventArgs> baseKeyDown)
    {
        if (e.Key is not (Key.Space or Key.Enter) || !owner.IsFocused || !owner.IsEffectivelyEnabled)
        {
            baseKeyDown(e);
            return;
        }

        if ((_keys ??= []).Add(e.Key) && _keys.Count == 1)
            ForwardSpace(owner, e, baseKeyDown);
        e.Handled = true;
    }

    internal void KeyUp(Button owner, KeyEventArgs e, Action<KeyEventArgs> baseKeyUp, Action click)
    {
        if (e.Key is not (Key.Space or Key.Enter))
        {
            baseKeyUp(e);
            return;
        }

        if (_keys?.Remove(e.Key) != true) return;
        var invoke = owner.IsFocused && owner.IsEffectivelyEnabled;
        if (!IsActive) ForwardSpace(owner, e, baseKeyUp);
        e.Handled = true;
        if (invoke) click();
    }

    // Button normally clicks on Enter down. Forward Space to maintain its read-only IsPressed,
    // suppressing native clicks in both ClickModes until the matching physical key is released.
    private void ForwardSpace(Button owner, KeyEventArgs e, Action<KeyEventArgs> forward)
    {
        SuppressClick = true;
        try { forward(new KeyEventArgs { Key = Key.Space, KeyModifiers = e.KeyModifiers, Source = owner }); }
        finally { SuppressClick = false; }
    }
}
