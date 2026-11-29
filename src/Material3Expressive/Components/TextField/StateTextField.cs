// TextField(state) / OutlinedTextField(state): the Avalonia editor owns native input.
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Avalonia.Utilities;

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
            SetAndRaise(EditingStateProperty, ref _state, value);
            WeakEvents.ThreadSafePropertyChanged.Subscribe(_state, this);
            ApplyState();
        }
    }
    protected override Type StyleKeyOverride => typeof(TextBox);
    public StateTextField() => WeakEvents.ThreadSafePropertyChanged.Subscribe(_state, this);

    void IWeakEventSubscriber<PropertyChangedEventArgs>.OnEvent(object? sender, WeakEvent ev, PropertyChangedEventArgs e)
    {
        if (sender == EditingState) ApplyState();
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
                else if (userEdit) SetTextFromEdit(this, text);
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
        if (change.Property == TextProperty || change.Property == CaretIndexProperty || change.Property == SelectionStartProperty || change.Property == SelectionEndProperty)
            CommitNativeValue();
    }

    private void CommitNativeValue()
    {
        if (_applying || _nativeChange != 0 || _state is null) return;
        _state.Commit(Text ?? string.Empty, new TextSelection(SelectionStart, SelectionEnd));
    }

    // Native editing updates Text, caret and the two endpoints separately inside one input event.
    protected override void OnTextInput(TextInputEventArgs e)
    {
        if (!e.Handled && InputTransformation is not null)
        {
            e.Handled = true;
            if (!IsReadOnly) InsertUserText(e.Text);
            return;
        }
        _nativeChange++;
        try { base.OnTextInput(e); }
        finally { _nativeChange--; }
        CommitNativeValue();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        var keys = Application.Current?.PlatformSettings?.HotkeyConfiguration;
        var undoOrRedo = keys is not null && keys.Undo.Concat(keys.Redo).Any(key => key.Matches(e));
        var before = EditingState;
        _nativeChange++;
        try { base.OnKeyDown(e); }
        finally { _nativeChange--; }
        if (!undoOrRedo && before == EditingState && InputTransformation is not null) TransformNativeSelectionOrEdit();
        else CommitNativeValue();
    }
}
