// TextField(state) / OutlinedTextField(state): the Avalonia editor owns native input.
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Avalonia.Utilities;

namespace Material3Expressive.Components;

/// <summary>A Material TextBox whose committed value and directed selection are owned by TextFieldState.</summary>
public class StateTextField : TextBox, IWeakEventSubscriber<PropertyChangedEventArgs>
{
    public static readonly DirectProperty<StateTextField, TextFieldState> StateProperty =
        AvaloniaProperty.RegisterDirect<StateTextField, TextFieldState>(nameof(State), f => f.State, (f, s) => f.State = s);

    private TextFieldState _state = new();
    private int _nativeChange;
    private bool _applying;
    public TextFieldState State
    {
        get => _state;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (value == _state) return;
            WeakEvents.ThreadSafePropertyChanged.Unsubscribe(_state, this);
            SetAndRaise(StateProperty, ref _state, value);
            WeakEvents.ThreadSafePropertyChanged.Subscribe(_state, this);
            ApplyState();
        }
    }
    protected override Type StyleKeyOverride => typeof(TextBox);
    public StateTextField() => WeakEvents.ThreadSafePropertyChanged.Subscribe(_state, this);

    void IWeakEventSubscriber<PropertyChangedEventArgs>.OnEvent(object? sender, WeakEvent ev, PropertyChangedEventArgs e)
    {
        if (sender == State) ApplyState();
    }

    private void ApplyState()
    {
        var selection = State.Selection;
        if ((Text ?? string.Empty) == State.Text && SelectionStart == selection.Start && SelectionEnd == selection.End) return;
        _applying = true;
        try
        {
            if ((Text ?? string.Empty) != State.Text) SetCurrentValue(TextProperty, State.Text);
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
        _nativeChange++;
        try { base.OnTextInput(e); }
        finally { _nativeChange--; }
        CommitNativeValue();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        _nativeChange++;
        try { base.OnKeyDown(e); }
        finally { _nativeChange--; }
        CommitNativeValue();
    }
}
