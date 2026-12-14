using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Avalonia.VisualTree;
using Material3Expressive.Foundation.Interaction;

namespace Material3Expressive.Components;

public partial class StateTextField
{
    public static readonly StyledProperty<bool> AcceptTextDropsProperty =
        AvaloniaProperty.Register<StateTextField, bool>(nameof(AcceptTextDrops));

    /// <summary>Accept plain text copies at the pointer through the user input filter. Off by default.</summary>
    public bool AcceptTextDrops
    {
        get => GetValue(AcceptTextDropsProperty);
        set => SetValue(AcceptTextDropsProperty, value);
    }

    private IDisposable? _allowDrop;
    private TextDrop? _drop;

    private sealed class TextDrop(MaterialInteractionSource? source, int revision)
    {
        internal readonly MaterialInteractionSource? Source = source;
        internal readonly MaterialInteractionEvent.DragAndDropEnter Enter = new();
        internal int Revision = revision;
    }

    private bool CanReceiveDrop => AcceptTextDrops && DragDrop.GetAllowDrop(this) && this.IsAttachedToVisualTree() &&
        IsEffectivelyEnabled && !IsReadOnly && PasswordChar == default && !GetValue(TextInputOptions.IsSensitiveProperty) &&
        GetValue(TextInputOptions.ContentTypeProperty) is not (TextInputContentType.Password or TextInputContentType.Pin);

    private void UpdateDropTarget()
    {
        _allowDrop?.Dispose();
        _allowDrop = AcceptTextDrops ? SetValue(DragDrop.AllowDropProperty, true, BindingPriority.Style) : null;
    }

    private void EndDrop()
    {
        if (_drop is not { } drop) return;
        _drop = null;
        drop.Source?.Emit(new MaterialInteractionEvent.DragAndDropExit(drop.Enter));
    }

    private void OnTextDrag(DragEventArgs e)
    {
        var entering = e.RoutedEvent == DragDrop.DragEnterEvent;
        if (entering || e.RoutedEvent == DragDrop.DragLeaveEvent) EndDrop();
        if (e.RoutedEvent == DragDrop.DragLeaveEvent) return;
        var copy = (e.DragEffects & DragDropEffects.Copy) != 0;
        e.DragEffects = DragDropEffects.None;
        var revision = Edits.Revision;
        if (!CanReceiveDrop || !copy || (!entering && _drop?.Revision != revision) ||
            this.FindDescendantOfType<SecureTextPresenter>() is not { PreeditText: null or "" } presenter ||
            !TryReadTransfer(e.DataTransfer, false, out _) || revision != Edits.Revision || !CanReceiveDrop)
        {
            EndDrop();
            return;
        }

        e.Handled = true;
        if (entering)
        {
            var hover = _drop = new TextDrop(GetValue(TextFieldThemeDefaults.EffectiveInteractionSourceProperty), revision);
            hover.Source?.Emit(hover.Enter);
        }
        if (_drop is not { } drop) return;
        var dropping = e.RoutedEvent == DragDrop.DropEvent;
        try
        {
            if (drop.Revision != Edits.Revision) return;
            if (!entering && !MoveDropCaret(e, presenter, drop)) return;
            if (dropping)
            {
                // Exiting the target and asking the source for data can both run application code.
                EndDrop();
                if (!Current() || !TryReadTransfer(e.DataTransfer, true, out var text) || !Current()) return;
                var state = EditingState;
                var before = state.Text;
                InsertUserText(text, allowMerge: false);
                if (EditingState != state || state.Text == before) return;
            }
            e.DragEffects = DragDropEffects.Copy;
        }
        finally
        {
            if (_drop == drop && (dropping || e.DragEffects == DragDropEffects.None)) EndDrop();
        }

        bool Current() => drop.Revision == Edits.Revision && _drop is null && CanReceiveDrop &&
            presenter.IsAttachedToVisualTree() && string.IsNullOrEmpty(presenter.PreeditText);
    }

    private bool MoveDropCaret(DragEventArgs e, SecureTextPresenter presenter, TextDrop drop)
    {
        TrackingOutputPointer = OutputTransformation is not null;
        int offset;
        try { offset = presenter.TextLayout.HitTestPoint(e.GetPosition(presenter)).TextPosition; }
        finally { TrackingOutputPointer = false; }
        if (_drop != drop || drop.Revision != Edits.Revision) return false;
        var caret = new TextSelection(offset, offset);
        _anchorAtEnd = _cursorAtEnd;
        if (EditingState.Selection != caret &&
            !CommitUserEdit(new TextFieldBuffer(EditingState) { Selection = caret })) return false;
        if (_drop != drop || EditingState.Selection != caret) return false;
        drop.Revision = Edits.Revision;
        RefreshPointerCaret();
        return _drop == drop && drop.Revision == Edits.Revision;
    }

    private static bool TryReadTransfer(IDataTransfer data, bool readText, out string? text)
    {
        text = null;
        try
        {
            if (!readText) return data.Contains(DataFormat.Text);
            text = data.TryGetText();
            return !string.IsNullOrEmpty(text);
        }
        catch (Exception error) when (error is TimeoutException or OperationCanceledException or UnauthorizedAccessException or COMException)
        {
            return false;
        }
    }
}
