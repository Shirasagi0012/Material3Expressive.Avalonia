// TextField(state) / OutlinedTextField(state): the Avalonia editor owns native input.
using System.ComponentModel;
using Avalonia;
using Avalonia.Automation.Peers;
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
    private TextFieldEditSession? _edits;
    private TextFieldEditSession Edits => _edits ??= new(ApplyState);
    public TextFieldState EditingState
    {
        get => _state;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (value == _state) return;
            EndInputClient();
            _state.Unsubscribe(this);
            SetAndRaise(EditingStateProperty, ref _state, value);
            if (_state != value) return;
            InvalidateOutput();
            SubscribeState();
            Edits.StateChanged();
            RefreshStyles();
            if (IsFocused)
                RaiseEvent(new TextInputMethodClientRequeryRequestedEventArgs { RoutedEvent = InputMethod.TextInputMethodClientRequeryRequestedEvent });
        }
    }
    protected override Type StyleKeyOverride => typeof(TextBox);
    public StateTextField()
    {
        MaterialTextField.SetEditorTextOptions(this);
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
        _state.Subscribe(this);
        UpdateHistoryAvailability();
    }

    private void UpdateHistoryAvailability()
    {
        SetAndRaise(CanUndoProperty, ref _canUndo, IsUndoEnabled && EditingState.UndoState.CanUndo);
        SetAndRaise(CanRedoProperty, ref _canRedo, IsUndoEnabled && EditingState.UndoState.CanRedo);
    }

    void IWeakEventSubscriber<PropertyChangedEventArgs>.OnEvent(object? sender, WeakEvent ev, PropertyChangedEventArgs e)
    {
        if (sender == EditingState)
        {
            Edits.StateChanged();
            if (e.PropertyName is nameof(TextFieldState.TextStyles) or nameof(TextFieldState.ParagraphStyles)) RefreshStyles();
        }
        else if (sender == EditingState.UndoState) UpdateHistoryAvailability();
    }

    private void RefreshStyles()
    {
        this.FindDescendantOfType<SecureTextPresenter>()?.RefreshDisplay();
        (ControlAutomationPeer.FromElement(this) as StateFieldPeer)?.RefreshValue();
    }

    private void ApplyState() => ApplyValue(EditingState.Text, EditingState.Selection);

    private void ApplyValue(string text, TextSelection selection, bool userEdit = false, bool correctNativeEdit = false)
    {
        if ((Text ?? string.Empty) == text && SelectionStart == selection.Start && SelectionEnd == selection.End) return;
        using var edit = Edits.Begin();
        if ((Text ?? string.Empty) != text)
        {
            if (correctNativeEdit) SynchronizeNativeText(this, text);
            else if (userEdit) MaterialTextField.SetTextFromEdit(this, text);
            else SetCurrentValue(TextProperty, text);
        }
        if (!edit.IsCurrent) return;
        SetCurrentValue(CaretIndexProperty, selection.End);
        SetCurrentValue(SelectionStartProperty, selection.Start);
        SetCurrentValue(SelectionEndProperty, selection.End);
    }

    private bool IsSensitiveInput => GetValue(TextInputOptions.IsSensitiveProperty) ||
        GetValue(TextInputOptions.ContentTypeProperty) is TextInputContentType.Password or TextInputContentType.Pin;
    private bool IsProtectedInput => PasswordChar != default || IsSensitiveInput;

    private static bool IsProtectionProperty(AvaloniaProperty property) =>
        property == PasswordCharProperty || property == TextInputOptions.IsSensitiveProperty ||
        property == TextInputOptions.ContentTypeProperty;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        using (Edits.Begin()) base.OnPropertyChanged(change);
        if (IsProtectionProperty(change.Property))
        {
            var requery = _inputClient is not null && IsFocused;
            EndInputClient();
            if (requery)
                RaiseEvent(new TextInputMethodClientRequeryRequestedEventArgs { RoutedEvent = InputMethod.TextInputMethodClientRequeryRequestedEvent });
        }
        if (change.Property == AcceptTextDropsProperty) UpdateDropTarget();
        if (_drop is not null && (change.Property == TextFieldThemeDefaults.EffectiveInteractionSourceProperty ||
            change.Property == OutputTransformationProperty || change.Property == InputTransformationProperty ||
            change.Property == LineLimitsProperty || !CanReceiveDrop)) EndDrop();
        if (change.Property == LineLimitsProperty) ApplyLineLimits();
        if (change.Property == OutputTransformationProperty) InvalidateOutput();
        if (change.Property == TextProperty && OutputTransformation is not null) _anchorAtEnd = _cursorAtEnd = false;
        if (change.Property == IsUndoEnabledProperty && _state is not null) UpdateHistoryAvailability();
        if (change.Property == TextProperty || change.Property == CaretIndexProperty || change.Property == SelectionStartProperty || change.Property == SelectionEndProperty)
            CommitNativeValue();
    }

    private void CommitNativeValue(bool allowMerge = false)
    {
        if (Edits.IsEditing || _state is null) return;
        _state.CommitNativeValue(Text ?? string.Empty, new(SelectionStart, SelectionEnd), allowMerge);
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
        var edit = Edits.Begin();
        using (edit) base.OnKeyDown(e);
        if (!edit.IsCurrent) return;
        if (InputTransformation is not null) TransformNativeSelectionOrEdit();
        else CommitNativeValue(allowMerge: true);
    }
}
