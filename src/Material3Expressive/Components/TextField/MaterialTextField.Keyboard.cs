// Single-line NEW_LINE dispatch from Foundation TextFieldKeyEventHandler and TextFieldDecoratorModifier.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.TextInput;

namespace Material3Expressive.Components;

/// <summary>A submit action and its optional default behavior for the originating text box.</summary>
public sealed class TextFieldKeyboardActionEventArgs : EventArgs
{
    private readonly TextBox _field;
    internal TextFieldKeyboardActionEventArgs(TextBox field, TextInputReturnKeyType action)
        => (_field, Action) = (field, action);

    public TextInputReturnKeyType Action { get; }
    public void PerformDefaultAction() => MaterialTextField.PerformDefaultKeyboardAction(_field, Action);
}

public static partial class MaterialTextField
{
    /// <summary>Replaces the default action for an explicit return-key type in a single-line Material text field.</summary>
    public static readonly AttachedProperty<EventHandler<TextFieldKeyboardActionEventArgs>?> KeyboardActionHandlerProperty =
        AvaloniaProperty.RegisterAttached<TextBox, EventHandler<TextFieldKeyboardActionEventArgs>?>(
            "KeyboardActionHandler", typeof(MaterialTextField));

    public static EventHandler<TextFieldKeyboardActionEventArgs>? GetKeyboardActionHandler(TextBox field) =>
        field.GetValue(KeyboardActionHandlerProperty);

    public static void SetKeyboardActionHandler(TextBox field, EventHandler<TextFieldKeyboardActionEventArgs>? handler) =>
        field.SetValue(KeyboardActionHandlerProperty, handler);

    internal static bool HandleReturnKey(TextBox field, KeyEventArgs e)
    {
        var submitModifiers = OperatingSystem.IsMacOS() ? KeyModifiers.Alt : KeyModifiers.Control;
        if (e.Handled || e.Source != field || e.Key != Key.Enter ||
            (e.KeyModifiers & ~(KeyModifiers.Shift | submitModifiers)) != 0) return false;

        e.Handled = PerformKeyboardAction(field, TextInputOptions.GetReturnKeyType(field));
        return e.Handled;
    }

    /// <summary>Dispatches an IME action supplied directly by the host. Returns whether the field consumed it.</summary>
    public static bool PerformKeyboardAction(TextBox field, TextInputReturnKeyType action)
    {
        ArgumentNullException.ThrowIfNull(field);
        if (field.IsReadOnly || !field.IsEffectivelyEnabled || field.AcceptsReturn) return false;
        if (action is not (TextInputReturnKeyType.Default or TextInputReturnKeyType.Return) &&
            GetKeyboardActionHandler(field) is { } handler)
        {
            handler(field, new(field, action));
            return true;
        }
        return PerformDefaultKeyboardAction(field, action);
    }

    internal static bool PerformDefaultKeyboardAction(TextBox field, TextInputReturnKeyType action)
    {
        switch (action)
        {
            case TextInputReturnKeyType.Next:
            case TextInputReturnKeyType.Previous:
                var direction = action == TextInputReturnKeyType.Next ? NavigationDirection.Next : NavigationDirection.Previous;
                TopLevel.GetTopLevel(field)?.FocusManager?.TryMoveFocus(direction);
                return true;
            case TextInputReturnKeyType.Done:
                // The pinned desktop software keyboard controller's hide operation is empty.
                return true;
            default:
                return false;
        }
    }
}
