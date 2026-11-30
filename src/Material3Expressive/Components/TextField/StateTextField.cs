// TextField(state) / OutlinedTextField(state): the Avalonia editor owns native input.
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Avalonia.Utilities;
using Avalonia.VisualTree;

namespace Material3Expressive.Components;

/// <summary>A Material TextBox whose committed value and directed selection are owned by TextFieldState.</summary>
public partial class StateTextField : TextBox, IWeakEventSubscriber<PropertyChangedEventArgs>
{
    public static readonly DirectProperty<StateTextField, TextFieldState> EditingStateProperty =
        AvaloniaProperty.RegisterDirect<StateTextField, TextFieldState>(nameof(EditingState), f => f.EditingState, (f, s) => f.EditingState = s);

    private TextFieldState _state = new();
    private int _nativeChange;
    private bool _applying;
    public TextFieldState EditingState
    {
        get => _state;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (value == _state) return;
            WeakEvents.ThreadSafePropertyChanged.Unsubscribe(_state, this);
            WeakEvents.ThreadSafePropertyChanged.Unsubscribe(_state.UndoState, this);
            SetAndRaise(EditingStateProperty, ref _state, value);
            InvalidateOutput();
            SubscribeState();
            ApplyState();
            this.FindDescendantOfType<SecureTextPresenter>()?.RefreshDisplay();
        }
    }
    protected override Type StyleKeyOverride => typeof(TextBox);
    public StateTextField()
    {
        SubscribeState();
        ApplyLineLimits();
        AddHandler(TextInputMethodClientRequestedEvent, OnInputClientRequested,
            Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);
    }

    public new static readonly DirectProperty<StateTextField, bool> CanUndoProperty = TextBox.CanUndoProperty.AddOwner<StateTextField>(f => f.CanUndo);
    public new static readonly DirectProperty<StateTextField, bool> CanRedoProperty = TextBox.CanRedoProperty.AddOwner<StateTextField>(f => f.CanRedo);
    private bool _canUndo, _canRedo;
    public new bool CanUndo => _canUndo;
    public new bool CanRedo => _canRedo;
    public new void Undo() { if (CanUndo) EditingState.UndoState.Undo(); }
    public new void Redo() { if (CanRedo) EditingState.UndoState.Redo(); }

    private void SubscribeState()
    {
        WeakEvents.ThreadSafePropertyChanged.Subscribe(_state, this);
        WeakEvents.ThreadSafePropertyChanged.Subscribe(_state.UndoState, this);
        UpdateHistoryAvailability();
    }

    private void UpdateHistoryAvailability()
    {
        SetAndRaise(CanUndoProperty, ref _canUndo, IsUndoEnabled && EditingState.UndoState.CanUndo);
        SetAndRaise(CanRedoProperty, ref _canRedo, IsUndoEnabled && EditingState.UndoState.CanRedo);
    }

    void IWeakEventSubscriber<PropertyChangedEventArgs>.OnEvent(object? sender, WeakEvent ev, PropertyChangedEventArgs e)
    {
        if (sender == EditingState) ApplyState();
        else if (sender == EditingState.UndoState) UpdateHistoryAvailability();
    }

    private void ApplyState() => ApplyValue(EditingState.Text, EditingState.Selection);

    private void ApplyValue(string text, TextSelection selection, bool userEdit = false, bool correctNativeEdit = false)
    {
        if ((Text ?? string.Empty) == text && SelectionStart == selection.Start && SelectionEnd == selection.End) return;
        _applying = true;
        try
        {
            if ((Text ?? string.Empty) != text)
            {
                if (correctNativeEdit) SynchronizeNativeText(this, text);
                else if (userEdit) MaterialTextField.SetTextFromEdit(this, text);
                else SetCurrentValue(TextProperty, text);
            }
            SetCurrentValue(CaretIndexProperty, selection.End);
            SetCurrentValue(SelectionStartProperty, selection.Start);
            SetCurrentValue(SelectionEndProperty, selection.End);
        }
        finally { _applying = false; }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        _nativeChange++;
        try { base.OnPropertyChanged(change); }
        finally { _nativeChange--; }
        if (change.Property == LineLimitsProperty) ApplyLineLimits();
        if (change.Property == OutputTransformationProperty) InvalidateOutput();
        if (change.Property == TextProperty && OutputTransformation is not null) _anchorAtEnd = _cursorAtEnd = false;
        if (change.Property == IsUndoEnabledProperty && _state is not null) UpdateHistoryAvailability();
        if (change.Property == TextProperty || change.Property == CaretIndexProperty || change.Property == SelectionStartProperty || change.Property == SelectionEndProperty)
            CommitNativeValue();
    }

    private void CommitNativeValue(bool allowMerge = false)
    {
        if (_applying || _nativeChange != 0 || _state is null) return;
        var text = Text ?? string.Empty;
        var selection = new TextSelection(SelectionStart, SelectionEnd);
        if (_state.Text == text) { _state.Publish(text, selection); return; }
        var buffer = NativeEditBuffer(text, selection);
        _state.Commit(buffer, allowMerge);
    }

    // Native editing updates Text, caret and the two endpoints separately inside one input event.
    protected override void OnTextInput(TextInputEventArgs e)
    {
        if (e.Handled) return;
        e.Handled = true;
        if (!IsReadOnly && IsEffectivelyEnabled) InsertUserText(e.Text);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (MoveOutputCursor(e)) return;
        var keys = Application.Current?.PlatformSettings?.HotkeyConfiguration;
        if (!e.Handled && IsUndoEnabled && !IsReadOnly && keys is not null)
        {
            if (keys.Undo.Any(key => key.Matches(e))) { EditingState.UndoState.Undo(); e.Handled = true; return; }
            if (keys.Redo.Any(key => key.Matches(e))) { EditingState.UndoState.Redo(); e.Handled = true; return; }
        }
        var before = EditingState;
        _nativeChange++;
        try { base.OnKeyDown(e); }
        finally { _nativeChange--; }
        if (before == EditingState && InputTransformation is not null) TransformNativeSelectionOrEdit();
        else CommitNativeValue(allowMerge: true);
    }
}
