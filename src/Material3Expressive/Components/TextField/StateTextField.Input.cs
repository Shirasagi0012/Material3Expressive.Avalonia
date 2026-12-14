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
        var start = Math.Min(SelectionStart, SelectionEnd);
        var end = Math.Max(SelectionStart, SelectionEnd);
        var retained = EditingState.Text.Length - (end - start);
        if (MaterialTextField.TryPrepareInput(this, input, retained, false, out var text))
            ReplaceAsUser(start, end, text, allowMerge);
    }

    private void ReplaceAsUser(int start, int end, string text, bool allowMerge = false)
    {
        var buffer = new TextFieldBuffer(EditingState);
        buffer.Replace(start, end, text);
        buffer.Selection = new(start + text.Length, start + text.Length);
        CommitUserEdit(buffer, allowMerge: allowMerge);
    }

    private void TransformNativeSelectionOrEdit()
    {
        var text = Text ?? string.Empty;
        var range = new TextSelection(SelectionStart, SelectionEnd);
        if (text == EditingState.Text && range == EditingState.Selection) return;
        var buffer = EditingState.NativeEditBuffer(text, range);
        var nativeChangedText = text != EditingState.Text;
        try { CommitUserEdit(buffer, nativeChangedText); }
        catch { ApplyValue(EditingState.Text, EditingState.Selection, correctNativeEdit: true); throw; }
    }

    private bool CommitUserEdit(TextFieldBuffer buffer, bool correctNativeEdit = false, bool allowMerge = true)
    {
        using var edit = Edits.Begin();
        try { InputTransformation?.TransformInput(buffer); }
        finally { buffer.FinishStyles(); }
        if (!edit.IsCurrent) return false;
        var text = buffer.ToString();
        var changed = EditingState.Text != text;
        ApplyValue(text, buffer.Selection, true, correctNativeEdit);
        if (!edit.IsCurrent) return false;
        if (changed) MaterialTextField.SnapshotUndoRedo(this, true);
        if (!edit.IsCurrent) return false;
        EditingState.Commit(buffer, allowMerge);
        return true;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        TrackingOutputPointer = OutputTransformation is not null;
        var edit = Edits.Begin();
        try { using (edit) base.OnPointerPressed(e); }
        finally { TrackingOutputPointer = false; }
        if (!edit.IsCurrent) return;
        if (SelectionStart == SelectionEnd) _anchorAtEnd = _cursorAtEnd;
        FinishPointerSelection();
        RefreshPointerCaret();
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        TrackingOutputPointer = OutputTransformation is not null && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed;
        var edit = Edits.Begin();
        try { using (edit) base.OnPointerMoved(e); }
        finally { TrackingOutputPointer = false; }
        if (!edit.IsCurrent) return;
        FinishPointerSelection();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        TrackingOutputPointer = OutputTransformation is not null;
        var edit = Edits.Begin();
        try { using (edit) base.OnPointerReleased(e); }
        finally { TrackingOutputPointer = false; }
        if (!edit.IsCurrent) return;
        if (SelectionStart == SelectionEnd) _anchorAtEnd = _cursorAtEnd;
        FinishPointerSelection();
        RefreshPointerCaret();
    }

    private void FinishPointerSelection()
    {
        if (InputTransformation is not null && !IsReadOnly) TransformNativeSelectionOrEdit();
        else CommitNativeValue();
    }

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "SetTextFromInternalSynchronization")]
    private static extern void SynchronizeNativeText(TextBox owner, string? value);

    static StateTextField()
    {
        NewLineProperty.OverrideDefaultValue<StateTextField>("\n");
        // SecureTextField shares this property via AddOwner.
        InputTransformationProperty.Changed.AddClassHandler<TextBox>((owner, e) =>
            owner.SetValue(TextFieldThemeDefaults.MaxTextLengthProperty, e.GetNewValue<TextFieldInputTransformation?>()?.MaxTextLength));
        AutomationProperties.HelpTextProperty.Changed.AddClassHandler<StateTextField>(TextFieldThemeDefaults.PublishHelpChange);
        foreach (var route in new[] { DragDrop.DragEnterEvent, DragDrop.DragOverEvent, DragDrop.DragLeaveEvent, DragDrop.DropEvent })
            route.AddClassHandler<StateTextField>((field, e) =>
            {
                if (field.AcceptTextDrops) field.OnTextDrag(e);
            });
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
        var pasting = e.RoutedEvent == PastingFromClipboardEvent;
        if (!pasting && IsProtectedInput)
        {
            e.Handled = true;
            return;
        }
        if (copy && OutputTransformation is null) return;
        e.Handled = true;
        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (!IsEffectivelyEnabled || IsReadOnly && !copy || clipboard is null) return;
        var revision = Edits.Revision;
        var state = EditingState;
        var range = state.Selection;
        var text = state.Text;
        var start = Math.Min(range.Start, range.End);
        var end = Math.Max(range.Start, range.End);
        string? paste = null;
        try
        {
            if (pasting) paste = await clipboard.TryGetTextAsync();
            else await clipboard.SetTextAsync(GetClipboardText(text, range));
        }
        catch (Exception error) when (error is TimeoutException or OperationCanceledException or UnauthorizedAccessException or COMException)
        {
            Logger.TryGet(LogEventLevel.Warning, "Control")?.Log(this, "Clipboard access failed: {Error}", error);
            return;
        }
        if (copy || revision != Edits.Revision || !IsEffectivelyEnabled || IsReadOnly) return;
        if (pasting) InsertUserText(paste, allowMerge: false);
        else if (EditingState.Selection == range && EditingState.Text == text) ReplaceAsUser(start, end, string.Empty);
    }

    private string GetClipboardText(string text, TextSelection range)
    {
        if (OutputTransformation is not null)
        {
            var output = FormatOutput(text, range);
            if (output.Styles.Count == 0)
            {
                text = output.Text;
                range = new(DisplayOffset(output.Map, range.Start), DisplayOffset(output.Map, range.End));
            }
        }
        return text[Math.Min(range.Start, range.End)..Math.Max(range.Start, range.End)];
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new StateFieldPeer(this);

    // TextBoxAutomationPeer.Value and SetValue are non-virtual. Both the
    // concrete peer and its provider must use the same disclosure and edit policy.
    protected class StateFieldPeer : ControlAutomationPeer, IValueProvider
    {
        private readonly StateTextField owner;
        private string? _lastValue;
        private bool _wasProtected;
        public StateFieldPeer(StateTextField owner) : base(owner)
        {
            this.owner = owner;
            _lastValue = Value;
            _wasProtected = owner.IsProtectedInput;
            owner.PropertyChanged += OwnerPropertyChanged;
        }
        public new StateTextField Owner => owner;
        public bool IsReadOnly => owner.IsReadOnly;
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Edit;
        protected override string? GetPlaceholderTextCore() => owner.PlaceholderText;
        public string? Value
        {
            get
            {
                if (owner.IsSensitiveInput) return string.Empty;
                if (owner.PasswordChar != default)
                    return owner.Text is { } text ? new string(owner.PasswordChar, text.Length) : null;
                if (owner.OutputTransformation is null) return owner.Text;
                var source = owner.Text ?? string.Empty;
                var output = owner.FormatOutput(source, new(owner.SelectionStart, owner.SelectionEnd));
                return output.Styles.Count == 0 ? output.Text : source;
            }
        }
        protected virtual void OwnerPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
        {
            if (e.Property != TextProperty && e.Property != OutputTransformationProperty && !IsProtectionProperty(e.Property) &&
                e.Property != SelectionStartProperty && e.Property != SelectionEndProperty) return;
            RefreshValue();
        }
        internal void RefreshValue()
        {
            var next = Value;
            // Entering protected mode also revokes the previous cleartext in
            // a property change notification, even for a preexisting peer.
            var previous = owner.IsProtectedInput && !_wasProtected ? string.Empty : _lastValue;
            _wasProtected = owner.IsProtectedInput;
            if (_lastValue == next) return;
            _lastValue = next;
            RaisePropertyChangedEvent(ValuePatternIdentifiers.ValueProperty, previous, next);
        }
        public void SetValue(string? value)
        {
            if (!owner.IsReadOnly && owner.IsEffectivelyEnabled &&
                MaterialTextField.TryPrepareInput(owner, value, 0, true, out var replacement))
                owner.ReplaceAsUser(0, owner.EditingState.Text.Length, replacement);
        }
    }
}
