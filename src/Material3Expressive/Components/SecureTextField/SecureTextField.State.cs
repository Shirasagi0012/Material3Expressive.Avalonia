using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input.TextInput;
using Avalonia.Utilities;

namespace Material3Expressive.Components;

public partial class SecureTextField : IWeakEventSubscriber<PropertyChangedEventArgs>
{
    public static readonly DirectProperty<SecureTextField, TextFieldState?> EditingStateProperty =
        AvaloniaProperty.RegisterDirect<SecureTextField, TextFieldState?>(nameof(EditingState),
            field => field.EditingState, (field, state) => field.EditingState = state);

    private TextFieldState? _editingState;
    private IDisposable? _nativeHistoryLimit;
    private TextFieldEditSession? _edits;
    private TextFieldEditSession Edits => _edits ??= new(ApplyEditingState);

    /// <summary>Optional application-owned password, directed selection and history. Clearing the state clears the field.</summary>
    /// <remarks>The state and its snapshots contain plaintext. Do not save or log them.</remarks>
    public TextFieldState? EditingState
    {
        get => _editingState;
        set
        {
            if (value == _editingState) return;
            Edits.InvalidateInput();
            HideRevealedCharacter();
            MaterialSecureTextField.ResetInputClient(this);
            _editingState?.Unsubscribe(this);
            SetAndRaise(EditingStateProperty, ref _editingState, value);
            if (_editingState != value) return; // A binding can replace the state again during notification.
            if (value is not null)
            {
                // A single native snapshot has no predecessor. Even a TextBox-typed
                // caller cannot undo into a different password or maintain a second history.
                _nativeHistoryLimit ??= SetValue(UndoLimitProperty, 1, BindingPriority.Animation);
                value.Subscribe(this);
            }
            Edits.StateChanged();
            if (value is null)
            {
                _nativeHistoryLimit?.Dispose();
                _nativeHistoryLimit = null;
            }
            UpdateHistoryAvailability();
        }
    }

    public new static readonly DirectProperty<SecureTextField, bool> CanUndoProperty =
        TextBox.CanUndoProperty.AddOwner<SecureTextField>(field => field.CanUndo);
    public new static readonly DirectProperty<SecureTextField, bool> CanRedoProperty =
        TextBox.CanRedoProperty.AddOwner<SecureTextField>(field => field.CanRedo);
    private bool _canUndo, _canRedo;
    public new bool CanUndo => _editingState is null ? base.CanUndo : _canUndo;
    public new bool CanRedo => _editingState is null ? base.CanRedo : _canRedo;

    public new void Undo()
    {
        if (_editingState is null) base.Undo();
        else if (CanUndo) _editingState.UndoState.Undo();
    }

    public new void Redo()
    {
        if (_editingState is null) base.Redo();
        else if (CanRedo) _editingState.UndoState.Redo();
    }

    private void UpdateHistoryAvailability()
    {
        SetAndRaise(CanUndoProperty, ref _canUndo, IsUndoEnabled && _editingState?.UndoState.CanUndo == true);
        SetAndRaise(CanRedoProperty, ref _canRedo, IsUndoEnabled && _editingState?.UndoState.CanRedo == true);
    }

    void IWeakEventSubscriber<PropertyChangedEventArgs>.OnEvent(object? sender, WeakEvent ev, PropertyChangedEventArgs e)
    {
        if (sender == _editingState) Edits.StateChanged();
        else if (sender == _editingState?.UndoState) UpdateHistoryAvailability();
    }

    private void ApplyEditingState()
    {
        var text = _editingState?.Text ?? string.Empty;
        var selection = _editingState?.Selection ?? default;
        if ((Text ?? string.Empty) != text)
        {
            HideRevealedCharacter();
            SetCurrentValue(TextProperty, text);
        }
        if (!Edits.StatePending && (SelectionStart != selection.Start || SelectionEnd != selection.End || CaretIndex != selection.End))
            SetFilteredSelection(selection);
    }

    private void CommitNativeValue(bool allowMerge)
    {
        if (Edits.IsEditing || _editingState is not { } state) return;
        var text = Text ?? string.Empty;
        var range = new TextSelection(SelectionStart, SelectionEnd);
        if (!IsUndoEnabled && text != state.Text)
        {
            state.UndoState.ClearHistory();
            state.Publish(text, range);
        }
        else state.CommitNativeValue(text, range, allowMerge);
    }

    // TextBox emits changes to text, caret and both endpoints within a single
    // gesture. Publish the accepted result once, including filter corrections.
    private readonly struct NativeEdit : IDisposable
    {
        private readonly SecureTextField _field;
        private readonly bool _allowMerge;
        private readonly TextFieldEditSession.Edit _edit;

        internal NativeEdit(SecureTextField field, bool allowMerge = true)
        {
            _field = field;
            _allowMerge = allowMerge;
            _edit = field.Edits.Begin();
        }

        public void Dispose()
        {
            _edit.Dispose();
            if (_edit.IsCurrent) _field.CommitNativeValue(_allowMerge);
        }
    }
}
