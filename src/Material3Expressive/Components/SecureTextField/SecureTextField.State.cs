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
    private int _editDepth;
    private int _inputEpoch;
    private bool _stateSyncPending;

    /// <summary>Optional application-owned password, directed selection and history. Clearing the state clears the field.</summary>
    /// <remarks>The state and its snapshots contain plaintext. Do not save or log them.</remarks>
    public TextFieldState? EditingState
    {
        get => _editingState;
        set
        {
            if (value == _editingState) return;
            ++_inputEpoch;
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
            ApplyEditingState();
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
        if (sender == _editingState) ApplyEditingState();
        else if (sender == _editingState?.UndoState) UpdateHistoryAvailability();
    }

    private void ApplyEditingState()
    {
        // TextBox finishes a native edit by pushing the original proposal through
        // its two-way presenter and moving the caret, even after TextChanging.
        // A replacement state must win after those writes, including its selection.
        _stateSyncPending = true;
        if (_editDepth != 0) return;
        while (_stateSyncPending)
        {
            _stateSyncPending = false;
            var text = _editingState?.Text ?? string.Empty;
            var selection = _editingState?.Selection ?? default;
            var changed = (Text ?? string.Empty) != text;
            if (!changed && SelectionStart == selection.Start && SelectionEnd == selection.End) return;
            _editDepth++;
            try
            {
                if (changed)
                {
                    HideRevealedCharacter();
                    SetCurrentValue(TextProperty, text);
                }
                if (!_stateSyncPending) SetFilteredSelection(selection);
            }
            finally { _editDepth--; }
        }
    }

    private void CommitNativeValue(bool allowMerge)
    {
        if (_editDepth != 0) return;
        if (_stateSyncPending)
        {
            ApplyEditingState();
            return;
        }
        if (_editingState is not { } state) return;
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
        private readonly int _epoch;

        internal NativeEdit(SecureTextField field, bool allowMerge = true)
        {
            _field = field;
            _allowMerge = allowMerge;
            _epoch = field._inputEpoch;
            field._editDepth++;
        }

        public void Dispose()
        {
            _field._editDepth--;
            if (_field._inputEpoch == _epoch || _field._stateSyncPending) _field.CommitNativeValue(_allowMerge);
        }
    }
}
