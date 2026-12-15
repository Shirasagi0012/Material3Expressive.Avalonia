using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace Material3Expressive.Components;

public partial class SecureTextField
{
    public static readonly StyledProperty<TextFieldInputTransformation?> InputTransformationProperty =
        StateTextField.InputTransformationProperty.AddOwner<SecureTextField>();

    /// <summary>Checks or changes a user edit before publishing the password and deciding which character to reveal.</summary>
    public TextFieldInputTransformation? InputTransformation
    {
        get => GetValue(InputTransformationProperty);
        set => SetValue(InputTransformationProperty, value);
    }

    private bool _suppressPreeditReveal;

    private bool TransformInput(TextFieldBuffer buffer)
    {
        var epoch = Edits.Revision;
        // A password proposal carries text and selection only. Do not let a
        // visual span change the observed edit range used by reveal-last-typed.
        buffer.FinishStyles();
        InputTransformation!.TransformInput(buffer);
        return epoch == Edits.Revision;
    }

    private void ReplaceInput(string? input, int start, int end, bool allowEmpty = false)
    {
        var original = Text ?? string.Empty;
        var retained = original.Length - (end - start);
        if (!MaterialTextField.TryPrepareInput(this, input, retained, allowEmpty, out var replacement)) return;

        TextFieldBuffer? buffer = null;
        if (InputTransformation is not null)
        {
            buffer = new TextFieldBuffer(original, new(SelectionStart, SelectionEnd));
            buffer.Replace(start, end, replacement);
            buffer.Selection = new(start + replacement.Length, start + replacement.Length);
            var proposed = buffer.ToString();
            if (!TransformInput(buffer)) return;
            if (replacement.Length == 0 || buffer.ToString() != proposed)
            {
                CommitFilteredInput(buffer);
                return;
            }
        }

        // Keyboard, paste and automation share TextBox's typing and undo path.
        if (Math.Min(SelectionStart, SelectionEnd) != start || Math.Max(SelectionStart, SelectionEnd) != end)
            SetFilteredSelection(new(start, end));
        if (replacement.Length == 0)
        {
            SelectedText = string.Empty;
            HideRevealedCharacter();
            return;
        }
        base.OnTextInput(new TextInputEventArgs { Text = replacement, RoutedEvent = TextInputEvent });
        if (buffer is not null)
        {
            SetFilteredSelection(buffer.Selection);
            RevealFilteredChange(buffer);
        }
        else if (replacement.Length == 1 && Text?.Length == retained + 1 && SelectionStart == SelectionEnd)
            ApplyUserChange(start, replacement[0]);
        else HideRevealedCharacter();
    }

    private void CommitFilteredInput(TextFieldBuffer buffer)
    {
        var accepted = buffer.ToString();
        var changed = accepted != (Text ?? string.Empty);
        if (changed)
        {
            MaterialTextField.SnapshotUndoRedo(this, true);
            MaterialTextField.SetTextFromEdit(this, accepted);
        }
        SetFilteredSelection(buffer.Selection);
        if (changed) MaterialTextField.SnapshotUndoRedo(this, true);
        RevealFilteredChange(buffer);
    }

    internal bool FilterPreedit(TextInputMethodClient inner, string text, int? cursor)
    {
        using var edit = new NativeEdit(this);
        if (IsReadOnly || !IsEffectivelyEnabled) return false;
        var committed = Text ?? string.Empty;
        var previous = _presenter?.PreeditText ?? string.Empty;
        var start = Math.Min(SelectionStart, SelectionEnd);
        var end = Math.Max(SelectionStart, SelectionEnd);
        var original = committed;
        var selection = new TextSelection(SelectionStart, SelectionEnd);
        if (previous.Length > 0)
        {
            original = committed.Remove(start, end - start).Insert(start, previous);
            end = start + previous.Length;
            var oldCursor = start + Math.Clamp(_presenter?.PreeditTextCursorPosition ?? previous.Length, 0, previous.Length);
            selection = new(oldCursor, oldCursor);
        }
        var buffer = new TextFieldBuffer(original, selection);
        buffer.Replace(start, end, text);
        var next = start + Math.Clamp(cursor ?? text.Length, 0, text.Length);
        buffer.Selection = new(next, next);
        var proposed = buffer.ToString();
        if (!TransformInput(buffer)) return true;
        if (buffer.ToString() == proposed && buffer.Selection == new TextSelection(next, next))
        {
            _suppressPreeditReveal = buffer.Changes.Count != 1 || buffer.Changes[0].Range != new TextSelection(start, start + 1);
            try
            {
                inner.SetPreeditText(text, cursor);
                if (_suppressPreeditReveal) HideRevealedCharacter();
            }
            finally { _suppressPreeditReveal = false; }
            return false;
        }
        // TextFieldState.syncMainBufferToTemporaryBuffer commits composition when
        // a filter rewrites text or selection. Tell the native IME to restart there.
        inner.SetPreeditText(null);
        CommitFilteredInput(buffer);
        return true;
    }

    private void FilterDeletion(TextSelection original, bool backward, bool wholeWord)
    {
        // TextBox.OnKeyDown (12.1.5) obtains the deletion range from the shaped
        // presenter. Filter the proposed range before writing even the base value
        // of TextProperty; a rejected value in the coercion cache can resurface.
        if (SelectionStart == SelectionEnd && wholeWord)
        {
            if (backward) SelectWordBackward(this);
            else SelectWordForward(this);
        }
        var start = Math.Min(SelectionStart, SelectionEnd);
        var end = Math.Max(SelectionStart, SelectionEnd);
        if (start == end)
        {
            var hit = _presenter!.GetNextCharacterHit(backward ? LogicalDirection.Backward : LogicalDirection.Forward);
            var boundary = hit.FirstCharacterIndex + hit.TrailingLength;
            if (backward)
            {
                var layout = _presenter.TextLayout;
                var line = layout.TextLines[layout.GetLineIndexFromCharacterIndex(CaretIndex, true)];
                var backspace = line.GetBackspaceCaretCharacterHit(new CharacterHit(CaretIndex)).FirstCharacterIndex;
                if (boundary < backspace && backspace < CaretIndex) boundary = backspace;
            }
            start = Math.Min(boundary, CaretIndex);
            end = Math.Max(boundary, CaretIndex);
        }
        if (start == end) return;
        var buffer = new TextFieldBuffer(Text ?? string.Empty, original);
        buffer.Delete(start, end);
        buffer.Selection = new(start, start);
        if (!TransformInput(buffer)) return;
        CommitFilteredInput(buffer);
    }

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "SetSelectionForControlBackspace")]
    private static extern void SelectWordBackward(TextBox owner);
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "SetSelectionForControlDelete")]
    private static extern void SelectWordForward(TextBox owner);

    private void SetFilteredSelection(TextSelection selection)
    {
        SetCurrentValue(CaretIndexProperty, selection.End);
        SetCurrentValue(SelectionStartProperty, selection.Start);
        SetCurrentValue(SelectionEndProperty, selection.End);
        _presenter?.MoveCaretToTextPosition(selection.End);
    }

    internal void SelectAllFromIme(TextInputMethodClient inner)
    {
        using var edit = new NativeEdit(this);
        var original = new TextSelection(SelectionStart, SelectionEnd);
        inner.ExecuteContextMenuAction(ContextMenuAction.SelectAll);
        FilterSelection(original);
    }

    private void FilterSelection(TextSelection original)
    {
        var next = new TextSelection(SelectionStart, SelectionEnd);
        if (original == next) return;
        // A user selection runs PasswordInputTransformation even without a custom
        // filter. There is no inserted unit to reveal. State.Edit bypasses this path.
        if (InputTransformation is null || IsReadOnly)
        {
            HideRevealedCharacter();
            return;
        }
        var buffer = new TextFieldBuffer(Text ?? string.Empty, original) { Selection = next };
        if (!TransformInput(buffer)) return;
        CommitFilteredInput(buffer);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        using var edit = new NativeEdit(this);
        var original = new TextSelection(SelectionStart, SelectionEnd);
        base.OnPointerPressed(e);
        FilterSelection(original);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        using var edit = new NativeEdit(this);
        var original = new TextSelection(SelectionStart, SelectionEnd);
        base.OnPointerMoved(e);
        FilterSelection(original);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        using var edit = new NativeEdit(this);
        var original = new TextSelection(SelectionStart, SelectionEnd);
        base.OnPointerReleased(e);
        FilterSelection(original);
    }

    private void RevealFilteredChange(TextFieldBuffer buffer)
    {
        // BasicSecureTextField chains passwordInputTransformation after the application's filter.
        var range = buffer.Changes.Count == 1 ? buffer.Changes[0].Range : default;
        if (!buffer.HasSelection && range.End - range.Start == 1)
            ApplyUserChange(range.Start, buffer[range.Start]);
        else HideRevealedCharacter();
    }
}
