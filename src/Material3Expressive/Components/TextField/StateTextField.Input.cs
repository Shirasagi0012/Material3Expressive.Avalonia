// EditingState-based BasicTextField user edits, with native Avalonia clipboard and undo support.
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Input.TextInput;
using Avalonia.Interactivity;
using Avalonia.Logging;

namespace Material3Expressive.Components;

public partial class StateTextField
{
    public static readonly StyledProperty<TextFieldInputTransformation?> InputTransformationProperty =
        AvaloniaProperty.Register<StateTextField, TextFieldInputTransformation?>(nameof(InputTransformation));
    public TextFieldInputTransformation? InputTransformation
    {
        get => GetValue(InputTransformationProperty);
        set => SetValue(InputTransformationProperty, value);
    }

    private void InsertUserText(string? input, bool allowMerge = true)
    {
        // SingleLineCodepointTransformation affects presentation only. Keep CR/LF in
        // the editing buffer while retaining the native editor's DEL screening.
        var text = LineLimits.IsSingleLine ? input?.Replace("\u007f", "") : SanitizeInputText(this, input);
        if (string.IsNullOrEmpty(text)) return;
        var start = Math.Min(SelectionStart, SelectionEnd);
        var end = Math.Max(SelectionStart, SelectionEnd);
        if (MaxLength > 0) text = text[..Math.Clamp(MaxLength - (EditingState.Text.Length - (end - start)), 0, text.Length)];
        if (text.Length != 0) ReplaceAsUser(start, end, text, allowMerge);
    }

    private void ReplaceAsUser(int start, int end, string text, bool allowMerge = false)
    {
        var buffer = new TextFieldBuffer(EditingState.Text, EditingState.Selection);
        buffer.Replace(start, end, text);
        buffer.Selection = new(start + text.Length, start + text.Length);
        CommitUserEdit(buffer, allowMerge: allowMerge);
    }

    private void TransformNativeSelectionOrEdit()
    {
        var text = Text ?? string.Empty;
        var range = new TextSelection(SelectionStart, SelectionEnd);
        if (text == EditingState.Text && range == EditingState.Selection) return;
        var buffer = NativeEditBuffer(text, range);
        var nativeChangedText = text != EditingState.Text;
        try { CommitUserEdit(buffer, nativeChangedText); }
        catch { ApplyValue(EditingState.Text, EditingState.Selection, correctNativeEdit: true); throw; }
    }

    private TextFieldBuffer NativeEditBuffer(string text, TextSelection range)
    {
        var buffer = new TextFieldBuffer(EditingState.Text, EditingState.Selection);
        var removed = EditingState.Text.Length - text.Length;
        // A native deletion leaves its cursor at the deletion start. With repeated
        // characters, a prefix/suffix diff alone would report the wrong occurrence.
        if (removed > 0 && range.Start == range.End &&
            EditingState.Text.AsSpan(0, range.End).SequenceEqual(text.AsSpan(0, range.End)) &&
            EditingState.Text.AsSpan(range.End + removed).SequenceEqual(text.AsSpan(range.End)))
            buffer.Delete(range.End, range.End + removed);
        else
        {
            var left = Math.Min(buffer.OriginalSelection.Start, buffer.OriginalSelection.End);
            var right = Math.Max(buffer.OriginalSelection.Start, buffer.OriginalSelection.End);
            if (text != buffer.OriginalText && range.Start == range.End && range.End >= left &&
                text.Length - range.End == buffer.OriginalText.Length - right &&
                text.AsSpan(0, left).SequenceEqual(buffer.OriginalText.AsSpan(0, left)) &&
                text.AsSpan(range.End).SequenceEqual(buffer.OriginalText.AsSpan(right)))
                buffer.Replace(left, right, text[left..range.End]);
            else buffer.SetTextIfChanged(text);
        }
        buffer.Selection = range;
        return buffer;
    }

    private void CommitUserEdit(TextFieldBuffer buffer, bool correctNativeEdit = false, bool allowMerge = true)
    {
        InputTransformation?.TransformInput(buffer);
        var text = buffer.ToString();
        var changed = EditingState.Text != text;
        ApplyValue(text, buffer.Selection, true, correctNativeEdit);
        if (changed) SnapshotUndoRedo(this, true);
        EditingState.Commit(buffer, allowMerge);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        TrackingOutputPointer = OutputTransformation is not null;
        _nativeChange++;
        try { base.OnPointerPressed(e); }
        finally { _nativeChange--; TrackingOutputPointer = false; }
        if (SelectionStart == SelectionEnd) _anchorAtEnd = _cursorAtEnd;
        FinishPointerSelection();
        RefreshPointerCaret();
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        TrackingOutputPointer = OutputTransformation is not null && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed;
        _nativeChange++;
        try { base.OnPointerMoved(e); }
        finally { _nativeChange--; TrackingOutputPointer = false; }
        FinishPointerSelection();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        TrackingOutputPointer = OutputTransformation is not null;
        _nativeChange++;
        try { base.OnPointerReleased(e); }
        finally { _nativeChange--; TrackingOutputPointer = false; }
        if (SelectionStart == SelectionEnd) _anchorAtEnd = _cursorAtEnd;
        FinishPointerSelection();
        RefreshPointerCaret();
    }

    private void FinishPointerSelection()
    {
        if (InputTransformation is not null && !IsReadOnly) TransformNativeSelectionOrEdit();
        else CommitNativeValue();
    }

    // The primaries are private/internal in Avalonia 12.1.5. SetTextFromEdit retains the
    // native undo transaction; assigning Text directly marks an external replacement.
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "SetTextFromEdit")]
    private static extern void SetTextFromEdit(TextBox owner, string? value);
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "SetTextFromInternalSynchronization")]
    private static extern void SynchronizeNativeText(TextBox owner, string? value);
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "SnapshotUndoRedo")]
    private static extern void SnapshotUndoRedo(TextBox owner, bool ignoreChangeCount);
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "SanitizeInputText")]
    private static extern string? SanitizeInputText(TextBox owner, string? value);

    static StateTextField()
    {
        NewLineProperty.OverrideDefaultValue<StateTextField>("\n");
        var observer = new ClipboardObserver();
        PastingFromClipboardEvent.RouteFinished.Subscribe(observer);
        CuttingToClipboardEvent.RouteFinished.Subscribe(observer);
        CopyingToClipboardEvent.RouteFinished.Subscribe(observer);
    }

    private sealed class ClipboardObserver : IObserver<RoutedEventArgs>
    {
        public void OnNext(RoutedEventArgs e)
        {
            if (!e.Handled && e.Source is StateTextField owner) owner.HandleClipboard(e);
        }
        public void OnError(Exception error) => throw error;
        public void OnCompleted() { }
    }

    private async void HandleClipboard(RoutedEventArgs e)
    {
        var copy = e.RoutedEvent == CopyingToClipboardEvent;
        if (copy && OutputTransformation is null) return;
        e.Handled = true;
        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (!IsEffectivelyEnabled || IsReadOnly && !copy || clipboard is null) return;
        var state = EditingState;
        var range = state.Selection;
        var text = state.Text;
        var pasting = e.RoutedEvent == PastingFromClipboardEvent;
        var start = Math.Min(range.Start, range.End);
        var end = Math.Max(range.Start, range.End);
        string? paste = null;
        try
        {
            if (pasting) paste = await clipboard.TryGetTextAsync();
            else if (OutputTransformation is not null)
            {
                if (PasswordChar != default) return;
                var visible = PresentedSelection;
                await clipboard.SetTextAsync(PresentedText[Math.Min(visible.Start, visible.End)..Math.Max(visible.Start, visible.End)]);
            }
            else await clipboard.SetTextAsync(text[start..end]);
        }
        catch (Exception error) when (error is TimeoutException or OperationCanceledException or UnauthorizedAccessException or COMException)
        {
            Logger.TryGet(LogEventLevel.Warning, "Control")?.Log(this, "Clipboard access failed: {Error}", error);
            return;
        }
        if (copy || state != EditingState || !IsEffectivelyEnabled || IsReadOnly) return;
        if (pasting) InsertUserText(paste, allowMerge: false);
        else if (EditingState.Selection == range && EditingState.Text == text) ReplaceAsUser(start, end, string.Empty);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new StateFieldPeer(this);

    protected class StateFieldPeer : TextBoxAutomationPeer, IValueProvider
    {
        private readonly StateTextField owner;
        private string? _lastValue;
        public StateFieldPeer(StateTextField owner) : base(owner)
        {
            this.owner = owner;
            _lastValue = DisplayedValue;
        }
        private string? DisplayedValue => owner.OutputTransformation is null || owner.PasswordChar != default
            ? Value : owner.PresentedText;
        string? IValueProvider.Value => DisplayedValue;
        protected override void OwnerPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
        {
            if (e.Property != TextProperty && e.Property != OutputTransformationProperty && e.Property != PasswordCharProperty &&
                e.Property != RevealPasswordProperty && e.Property != SelectionStartProperty && e.Property != SelectionEndProperty) return;
            var next = DisplayedValue;
            if (_lastValue == next) return;
            var previous = _lastValue;
            _lastValue = next;
            RaisePropertyChangedEvent(ValuePatternIdentifiers.ValueProperty, previous, next);
        }
        void IValueProvider.SetValue(string? value)
        {
            if (!owner.IsReadOnly && owner.IsEffectivelyEnabled)
                owner.ReplaceAsUser(0, owner.EditingState.Text.Length, value ?? string.Empty);
        }
    }
}
