// Fixed PaneExpansionDraggableModifier.kt and desktop Draggable.kt. Apache-2.0.
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Material3Expressive.Foundation;
using Material3Expressive.Foundation.Input;
using Material3Expressive.Foundation.Interaction;

namespace Material3Expressive.Components;

/// <summary>Horizontal divider gesture and accessible anchor action for a pane scaffold.</summary>
public sealed partial class PaneExpansionDragHandle : Border
{

    public static readonly StyledProperty<double> MinTouchTargetSizeProperty =
        AvaloniaProperty.Register<PaneExpansionDragHandle, double>(nameof(MinTouchTargetSize), 48, validate: n => double.IsFinite(n) && n >= 0);
    public double MinTouchTargetSize { get => GetValue(MinTouchTargetSizeProperty); set => SetValue(MinTouchTargetSizeProperty, value); }

    private ThreePaneScaffold? _owner;
    internal ThreePaneScaffold? Owner
    {
        get => _owner;
        set { if (_owner != value) { CancelPointer(); _owner = value; } }
    }

    private IPointer? _pointer;
    private float _down, _last;
    private ulong _mouseTime;
    private Point _mouseTargetPosition;
    private readonly VelocityTracker _velocity = new();
    private PaneExpansionState? _dragState;
    private MaterialInteractionEvent.DragStart? _start;
    private MaterialInteractionSource? _dragSource;
    public MaterialInteractionSource InteractionSource { get; } = new();
    private MaterialInteractionSource ActiveSource => Child is VerticalDragHandle visual ? visual.ActualInteractionSource : InteractionSource;
    private Control InputTarget => Parent?.Parent as PaneExpansionHandleSlot ?? (Control)this;

    public PaneExpansionDragHandle()
    {
        Background = Brushes.Transparent;
        Child = new VerticalDragHandle { InteractionSource = InteractionSource };
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        BeginPointer(e);
    }

    internal void BeginPointer(PointerPressedEventArgs e)
    {
        if (_pointer is not null || Owner is null || !IsEffectivelyEnabled ||
            !new Rect(InputTarget.Bounds.Size).Contains(e.GetPosition(InputTarget)) ||
            (e.Pointer.Type == PointerType.Mouse && !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)) return;
        _pointer = e.Pointer;
        _dragState = Owner.Expansion;
        _down = _last = PhysicalX(e);
        _velocity.Reset();
        _velocity.Add(e.Timestamp, _down);
        e.Pointer.Capture(this);
        if (Semantics?.OnClick is not null)
        {
            Focus(NavigationMethod.Pointer);
            _clicking = true;
            _interaction!.ConnectSource(ActiveSource);
            _interaction.StartPress(e.GetPosition(InputTarget));
            e.Handled = true;
        }
    }

    private float PhysicalX(PointerEventArgs e) =>
        (float)(e.GetPosition(TopLevel.GetTopLevel(this)).X * LayoutHelper.GetLayoutScale(this));

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (e.Pointer != _pointer || _dragState is not { } state) return;
        var x = PhysicalX(e);
        if (_start is null)
        {
            var slop = (float)((e.Pointer.Type == PointerType.Mouse ? .125 : 18) * LayoutHelper.GetLayoutScale(this));
            var displacement = x - _down;
            if (!new Rect(InputTarget.Bounds.Size).Contains(e.GetPosition(InputTarget))) EndClick(true);
            if (MathF.Abs(displacement) < slop) return;
            EndClick(true);
            if (_pointer != e.Pointer) return;
            _last = _down + MathF.CopySign(slop, displacement);
            state.BeginDrag();
            _dragSource = ActiveSource;
            _start = new MaterialInteractionEvent.DragStart();
            _dragSource.Emit(_start);
            if (_pointer != e.Pointer || _start is null) return;
            if (e.Pointer.Type == PointerType.Mouse) LayoutUpdated += OnDragLayoutUpdated;
        }
        if (e.Pointer.Type == PointerType.Mouse)
        {
            _mouseTime = e.Timestamp;
            _mouseTargetPosition = InputTarget.Bounds.Position;
        }
        _velocity.Add(e.Timestamp, x);
        var delta = x - _last;
        _last = x;
        state.DragBy(delta);
        e.Handled = true;
    }

    // Skiko SyntheticEventSender updates a stationary mouse after placement changes.
    // Draggable observes the same timestamp and root position, including a zero delta.
    private void OnDragLayoutUpdated(object? sender, EventArgs e)
    {
        if (_dragState is not { } state || _mouseTargetPosition == InputTarget.Bounds.Position) return;
        _mouseTargetPosition = InputTarget.Bounds.Position;
        _velocity.Add(_mouseTime, _last);
        state.DragBy(0);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_pointer != e.Pointer) return;
        var limit = (float)(8000 * LayoutHelper.GetLayoutScale(this));
        var click = _clicking && new Rect(InputTarget.Bounds.Size).Contains(e.GetPosition(InputTarget)) ? Semantics?.OnClick : null;
        EndClick(click is null);
        e.Handled |= _start is not null || click is not null;
        Finish(false, Math.Clamp(_velocity.Calculate(e.Timestamp), -limit, limit), true);
        click?.Invoke();
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        if (_pointer == e.Pointer) Finish(true, 0, true);
    }

    internal void CancelPointer() => Finish(true, 0, false);

    private void Finish(bool cancelled, float velocity, bool settle)
    {
        var pointer = _pointer;
        var state = _dragState;
        var start = _start;
        var source = _dragSource;
        if (pointer?.Type == PointerType.Mouse) LayoutUpdated -= OnDragLayoutUpdated;
        _pointer = null;
        _dragState = null;
        _dragSource = null;
        _start = null;
        EndClick(true);
        if (pointer?.Captured == this) pointer.Capture(null);
        if (start is null || state is null) return;
        source!.Emit(cancelled ? new MaterialInteractionEvent.DragCancel(start) : new MaterialInteractionEvent.DragStop(start));
        _ = state.EndDragAsync(velocity, !settle);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ChildProperty && Semantics?.OnClick is not null)
        {
            EndClick(true);
            CancelKeys();
            UpdateClickHandling();
        }
        else if (change.Property == SemanticsProperty) UpdateClickHandling();
        if (change.Property == MinTouchTargetSizeProperty) Owner?.InvalidateArrange();
        if ((change.Property == IsEffectivelyEnabledProperty && !IsEffectivelyEnabled) ||
            (change.Property == IsVisibleProperty && !IsVisible))
        {
            CancelPointer();
            CancelKeys();
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        CancelPointer();
        CancelKeys();
        _interaction?.ConnectSource(null);
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (Semantics?.OnClick is not null) UpdateClickHandling();
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new HandlePeer(this);

    private sealed class HandlePeer(PaneExpansionDragHandle handle) : ControlAutomationPeer(handle), IInvokeProvider
    {
        private PaneExpansionState? State => handle.Owner?.Expansion;
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Thumb;
        protected override string? GetNameCore() => AutomationProperties.GetName(handle) ?? (handle.Semantics is { } custom
            ? custom.Description : ThreePaneScaffold.Strings.Get("DragHandleContentDescription"));
        protected override string? GetItemStatusCore() => AutomationProperties.GetItemStatus(handle) ??
            (handle.Semantics is { } custom ? custom.StateDescription :
                State?.CurrentAnchor is { } anchor ? ThreePaneScaffold.Strings.Get("DragHandleStateDescription", null, Describe(anchor)) : null);
        protected override string? GetHelpTextCore() => AutomationProperties.GetHelpText(handle) ??
            (handle.Semantics is { } custom ? custom.ActionLabel :
                State?.NextAnchor is { } anchor ? ThreePaneScaffold.Strings.Get("DragHandleActionDescription", null, Describe(anchor)) : null);
        protected override object? GetProviderCore(Type type)
        {
            if (type != typeof(IInvokeProvider)) return base.GetProviderCore(type);
            var canInvoke = handle.Semantics is { } custom ? custom.OnClick is not null : State?.NextAnchor is not null;
            return canInvoke ? this : null;
        }
        protected override IReadOnlyList<AutomationPeer> GetChildrenCore() => [];
        public void Invoke()
        {
            if (!handle.IsEffectivelyEnabled || !handle.IsEffectivelyVisible) return;
            if (handle.Semantics is { } custom) custom.OnClick?.Invoke();
            else if (State is { NextAnchor: { } next } state)
                _ = state.AnimateToAsync(next);
        }

        private static string Describe(PaneExpansionAnchor anchor) => anchor switch
        {
            PaneExpansionAnchor.Proportion p => ThreePaneScaffold.Strings.Get("ProportionAnchorDescription", null, (int)(100 * p.Fraction)),
            PaneExpansionAnchor.Offset o => ThreePaneScaffold.Strings.Get(o.IsFromEnd ? "EndOffsetAnchorDescription" : "StartOffsetAnchorDescription", null, (int)o.Distance),
            _ => throw new InvalidOperationException()
        };
    }
}
