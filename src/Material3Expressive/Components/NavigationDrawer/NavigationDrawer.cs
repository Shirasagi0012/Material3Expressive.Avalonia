using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using ComposeAnimation;
using Material3Expressive.Foundation.Overlays;
using Material3Expressive.Foundation.Input;

namespace Material3Expressive.Components;

/// <summary>Two content slots shared by the three NavigationDrawer.kt containers.</summary>
public abstract class NavigationDrawer : ContentControl
{
    internal static readonly StyledProperty<Foundation.Motion.SpringSpec> OpenAnimationProperty = AvaloniaProperty.Register<NavigationDrawer, Foundation.Motion.SpringSpec>(nameof(OpenAnimation));
    internal Foundation.Motion.SpringSpec OpenAnimation { get => GetValue(OpenAnimationProperty); set => SetValue(OpenAnimationProperty, value); }
    internal static readonly StyledProperty<Foundation.Motion.SpringSpec> CloseAnimationProperty = AvaloniaProperty.Register<NavigationDrawer, Foundation.Motion.SpringSpec>(nameof(CloseAnimation));
    internal Foundation.Motion.SpringSpec CloseAnimation { get => GetValue(CloseAnimationProperty); set => SetValue(CloseAnimationProperty, value); }
    public static readonly StyledProperty<object?> DrawerContentProperty = AvaloniaProperty.Register<NavigationDrawer, object?>(nameof(DrawerContent));
    public static readonly StyledProperty<IDataTemplate?> DrawerContentTemplateProperty = AvaloniaProperty.Register<NavigationDrawer, IDataTemplate?>(nameof(DrawerContentTemplate));
    public object? DrawerContent { get => GetValue(DrawerContentProperty); set => SetValue(DrawerContentProperty, value); }
    public IDataTemplate? DrawerContentTemplate { get => GetValue(DrawerContentTemplateProperty); set => SetValue(DrawerContentTemplateProperty, value); }
    internal DrawerState? AnimatedState => (this as DismissibleNavigationDrawer)?.State;
    internal bool Gestures => this is DismissibleNavigationDrawer { GesturesEnabled: true };
    private DrawerState? _attachedState;
    private NavigationDrawerLayout? _layout;
    private ContentPresenter? _sheet;
    private IPointer? _pointer;
    private PointerPressedEventArgs? _pressInRoute;
    private Point _down, _last;
    private bool _dragging;
    private readonly VelocityTracker _velocity = new();
    private int _focusGeneration;
    private AnimationChildScope? _effects;
    private FlowDirection _gestureDirection;
    private int _gestureGeneration;

    protected NavigationDrawer()
    {
        AddHandler(PointerPressedEvent, PointerDown, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerPressedEvent, PointerDownBubbled, RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(PointerMovedEvent, PointerMove, RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(PointerReleasedEvent, PointerUp, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerCaptureLostEvent, PointerLost);
        AddHandler(Thumb.DragStartedEvent, ThumbDragStarted, RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(KeyUpEvent, EscapeUp);
    }
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        CancelPointer();
        if (_layout is not null) _layout.Owner = null;
        base.OnApplyTemplate(e);
        _layout = e.NameScope.Find<NavigationDrawerLayout>("PART_Layout");
        _sheet = e.NameScope.Find<ContentPresenter>("PART_Drawer");
        if (_layout is not null) _layout.Owner = this;
        AttachState();
    }
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _effects = AnimationScope.Get(this).CreateChild("Drawer effects");
        AttachState();
    }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        CancelPointer();
        if (_attachedState is { } state) { state.PropertyChanged -= StateChanged; state.Detach(this); }
        _attachedState = null;
        _focusGeneration++;
        _effects?.Dispose();
        _effects = null;
        base.OnDetachedFromVisualTree(e);
    }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == DismissibleNavigationDrawer.StateProperty) AttachState();
        if (change.Property == ModalNavigationDrawer.ScrimBrushProperty) _layout?.InvalidateArrange();
        if ((change.Property == DismissibleNavigationDrawer.GesturesEnabledProperty || change.Property == FlowDirectionProperty)
            && _pointer is { } pointer && _effects is { } scope)
        {
            var generation = _gestureGeneration;
            _ = scope.Launch(async ct =>
            {
                // AnchoredDraggable.update resets pointer input when its committed enabled or
                // reverseDirection changes. Preserve the old animation's composition-frame sample.
                if (!await scope.WaitForNextFrameAsync(ct)) return;
                if (generation == _gestureGeneration && _pointer == pointer
                    && (!Gestures || FlowDirection != _gestureDirection)) CancelPointer();
            }, "Drawer gesture configuration");
        }
        if (change.Property == IsEffectivelyEnabledProperty) CancelPointer();
    }
    private void AttachState()
    {
        if (!this.IsAttachedToVisualTree() || _attachedState == AnimatedState) return;
        // Finish the input owned by the previous state before rebinding. A captured
        // move/release must never reach a replacement whose anchors are not laid out yet.
        CancelPointer();
        _focusGeneration++;
        if (_attachedState is { } old) { old.PropertyChanged -= StateChanged; old.Detach(this); }
        _attachedState = AnimatedState;
        if (_attachedState is { } state) { state.Attach(this); state.PropertyChanged += StateChanged; }
        _layout?.InvalidateArrange();
        if (AnimatedState?.IsOpen == true) FocusDrawer();
    }
    private void StateChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        _layout?.InvalidateArrange();
        if (e.Property == DrawerState.IsOpenProperty)
        {
            if (AnimatedState?.IsOpen == true) FocusDrawer();
            else _focusGeneration++;
        }
    }
    private void FocusDrawer()
    {
        if (_effects is not { } scope) return;
        var generation = ++_focusGeneration;
        _ = scope.Launch(async ct =>
        {
            // LaunchedEffect(isOpen) runs after the next composition frame, including snapTo.
            if (!await scope.WaitForNextFrameAsync(ct)) return;
            if (generation == _focusGeneration && AnimatedState?.IsOpen == true && _sheet is not null)
                _sheet.GetVisualDescendants().OfType<Control>().FirstOrDefault(c => c.Focusable && c.IsEffectivelyVisible && c.IsEffectivelyEnabled)?.Focus();
        }, "Drawer focus after composition");
    }
    private void EscapeUp(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && AnimatedState is { IsOpen: true } state && _sheet is not null
            && e.Source is Visual source && (_sheet == source || _sheet.IsVisualAncestorOf(source)))
        { _ = state.CloseAsync(); e.Handled = true; }
    }
    internal void Dismiss(bool fromScrim)
    {
        if (AnimatedState is { IsOpen: true } state && (!fromScrim || Gestures) && state.Confirm(DrawerValue.Closed)) _ = state.CloseAsync();
    }
    private void PointerDown(object? sender, PointerPressedEventArgs e)
    {
        _pressInRoute = e;
        if (e.Handled || !Gestures || _pointer is not null
            || e.GetCurrentPoint(this).Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonPressed) return;
        // Positions in the mirrored drawer are already reversed. Track physical window X,
        // then apply anchoredDraggable's RTL direction once below.
        _pointer = e.Pointer; _down = _last = e.GetPosition(TopLevel.GetTopLevel(this));
        _gestureGeneration++;
        _gestureDirection = FlowDirection;
        _velocity.Reset(); _velocity.Add(e.Timestamp, (float)(_down.X * LayoutHelper.GetLayoutScale(this)));
    }

    private void PointerDownBubbled(object? sender, PointerPressedEventArgs e)
    {
        if (_pressInRoute != e) return;
        _pressInRoute = null;
        if (_pointer != e.Pointer || _dragging) return;
        if (e.Handled)
        {
            // Track buttons and text editors can claim the press and leave later moves unhandled.
            // The drawer's own scrim shares the press with its swipe-to-close gesture.
            if (e.Source is Visual handledSource && this.IsVisualAncestorOf(handledSource)
                && _layout?.IsScrimSource(handledSource) != true)
                CancelPointer();
            return;
        }
        // Let child controls process the press first. An unhandled press on the moving
        // sheet itself can still grab the animation without waiting for slop.
        if (Gestures
            && AnimatedState is { IsAnimationRunning: true } state
            && _sheet is { IsHitTestVisible: true } sheet && e.Source is Visual source
            && (source == sheet || sheet.IsVisualAncestorOf(source)))
            TryStartDrag(e, state);
    }

    private void ThumbDragStarted(object? sender, VectorEventArgs e)
    {
        // Native Thumb raises DragStarted synchronously inside PointerPressed, with no
        // pointer in VectorEventArgs. Associate it with the press currently on the route.
        if (!_dragging && _pointer is { } pointer && _pressInRoute is { Source: Visual source } press
            && press.Pointer == pointer && e.Source is Thumb thumb
            && (source == thumb || thumb.IsVisualAncestorOf(source)))
            CancelPointer();
    }

    private bool TryStartDrag(PointerEventArgs e, DrawerState state)
    {
        e.Pointer.Capture(this);
        if (_pointer != e.Pointer)
        {
            // Capture notifications can end the candidate (for example by replacing State).
            if (e.Pointer.Captured == this) e.Pointer.Capture(null);
            return false;
        }
        if (e.Pointer.Captured != this)
        {
            CancelPointer();
            return false;
        }
        _dragging = true;
        e.Handled = true;
        state.BeginDrag();
        return _pointer == e.Pointer && _dragging;
    }
    private void PointerMove(object? sender, PointerEventArgs e)
    {
        if (_pointer != e.Pointer) return;
        if (_dragging && e.Pointer.Captured != this)
        {
            CancelPointer();
            return;
        }
        if (e.Handled)
        {
            // Drop the candidate for this press as soon as a descendant claims movement.
            if (!_dragging && e.Source is Visual source && this.IsVisualAncestorOf(source)) CancelPointer();
            return;
        }
        if (!Gestures || AnimatedState is not { } state) return;
        var point = e.GetPosition(TopLevel.GetTopLevel(this)); _velocity.Add(e.Timestamp, (float)(point.X * LayoutHelper.GetLayoutScale(this)));
        var total = point.X - _down.X;
        var slop = e.Pointer.Type == PointerType.Mouse ? .125 : 18;
        if (!_dragging && Math.Abs(total) <= slop) return;
        if (!_dragging)
        {
            if (!TryStartDrag(e, state)) return;
            _last = new Point(_down.X + Math.Sign(total) * slop, _down.Y);
        }
        state.DragBy((float)((point.X - _last.X) * LayoutHelper.GetLayoutScale(this) * (FlowDirection == FlowDirection.RightToLeft ? -1 : 1)));
        _last = point; e.Handled = true;
    }
    private void PointerUp(object? sender, PointerReleasedEventArgs e)
    {
        if (_pointer != e.Pointer) return;
        if (!_dragging || e.Pointer.Captured != this)
        {
            CancelPointer();
            return;
        }
        var state = _attachedState!;
        var velocity = Math.Clamp(_velocity.Calculate(e.Timestamp), -float.MaxValue, float.MaxValue);
        var direction = FlowDirection == FlowDirection.RightToLeft ? -1 : 1;
        _dragging = false; _pointer = null;
        e.Handled = true;
        e.Pointer.Capture(null);
        if (state == _attachedState) _ = state.EndDrag(velocity * direction);
    }
    private void PointerLost(object? sender, PointerCaptureLostEventArgs e) { if (e.Source == this && _pointer == e.Pointer) CancelPointer(); }
    private void CancelPointer()
    {
        var pointer = _pointer; var dragged = _dragging;
        var state = _attachedState;
        _pointer = null; _dragging = false;
        // A potential parent drag does not own a descendant button's capture.
        if (dragged && pointer?.Captured == this) pointer.Capture(null);
        // AndroidX's pinned DragGestureNode.processDragCancel calls onDragStopped with zero
        // velocity. The locked desktop artifact does too; Core's Git source differs here.
        if (dragged && state is not null && state == _attachedState && this.IsAttachedToVisualTree()) _ = state.EndDrag(0);
    }
    protected override AutomationPeer OnCreateAutomationPeer() => new DrawerPeer(this);
    private sealed class DrawerPeer(NavigationDrawer owner) : ControlAutomationPeer(owner), ISelectionProvider, IInvokeProvider
    {
        public bool CanSelectMultiple => false;
        private bool CanDismiss => owner.AnimatedState?.IsOpen == true && owner.IsEffectivelyVisible && owner.IsAttachedToVisualTree();
        protected override object? GetProviderCore(Type type) =>
            type == typeof(IInvokeProvider) && !CanDismiss ? null : base.GetProviderCore(type);
        public bool IsSelectionRequired => false;
        public IReadOnlyList<AutomationPeer> GetSelection() => owner.GetVisualDescendants().OfType<NavigationDrawerItem>().Where(i => i.IsSelected)
            .Select(CreatePeerForElement).OfType<AutomationPeer>().ToArray();
        public void Invoke()
        {
            if (CanDismiss) owner.Dismiss(false);
        }
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Group;
        protected override string? GetNameCore() => base.GetNameCore() is { Length: > 0 } name ? name : OverlayStrings.Get("NavigationMenu");
    }
}

public class PermanentNavigationDrawer : NavigationDrawer { }

public class DismissibleNavigationDrawer : NavigationDrawer
{
    public static readonly StyledProperty<DrawerState> StateProperty = AvaloniaProperty.Register<DismissibleNavigationDrawer, DrawerState>(nameof(State));
    public static readonly StyledProperty<bool> GesturesEnabledProperty = AvaloniaProperty.Register<DismissibleNavigationDrawer, bool>(nameof(GesturesEnabled), true);
    public DrawerState State { get => GetValue(StateProperty); set => SetValue(StateProperty, value ?? throw new ArgumentNullException(nameof(value))); }
    public bool GesturesEnabled { get => GetValue(GesturesEnabledProperty); set => SetValue(GesturesEnabledProperty, value); }
    public DismissibleNavigationDrawer() => SetCurrentValue(StateProperty, new DrawerState());
}

public class ModalNavigationDrawer : DismissibleNavigationDrawer
{
    public static readonly StyledProperty<IBrush?> ScrimBrushProperty = AvaloniaProperty.Register<ModalNavigationDrawer, IBrush?>(nameof(ScrimBrush));
    public IBrush? ScrimBrush { get => GetValue(ScrimBrushProperty); set => SetValue(ScrimBrushProperty, value); }
}

internal sealed class DrawerScrim : Border
{
    private bool _pressed;
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) { _pressed = true; e.Pointer.Capture(this); e.Handled = true; }
    }
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        var invoke = _pressed && new Rect(Bounds.Size).Contains(e.GetPosition(this));
        _pressed = false; e.Pointer.Capture(null); e.Handled = true;
        if (invoke) this.FindAncestorOfType<NavigationDrawer>()?.Dismiss(true);
    }
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e) { _pressed = false; base.OnPointerCaptureLost(e); }
    protected override AutomationPeer OnCreateAutomationPeer() => new ScrimPeer(this);
    private sealed class ScrimPeer(DrawerScrim owner) : ControlAutomationPeer(owner), IInvokeProvider
    {
        protected override object? GetProviderCore(Type type) =>
            type == typeof(IInvokeProvider) && !owner.IsEffectivelyVisible ? null : base.GetProviderCore(type);
        public void Invoke()
        {
            if (owner.IsEffectivelyVisible) owner.FindAncestorOfType<NavigationDrawer>()?.Dismiss(true);
        }
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Button;
        protected override string? GetNameCore() => base.GetNameCore() is { Length: > 0 } name ? name : OverlayStrings.Get("CloseDrawer");
    }
}
