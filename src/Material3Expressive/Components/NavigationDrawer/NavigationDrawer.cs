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
using Avalonia.Media;
using Avalonia.VisualTree;
using ComposeAnimation;
using Material3Expressive.Foundation.Input;
using Material3Expressive.Foundation.Overlays;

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
    private DrawerState? _attachedState;
    private readonly DrawerDrag? _drag;

    private sealed class DrawerDrag(DismissibleNavigationDrawer owner) : HorizontalDrag(owner)
    {
        protected override bool Enabled => owner is { GesturesEnabled: true, IsSwipeEnabled: true }
            && owner._attachedState is { } state && float.IsFinite(state.ClosedPx);
        protected override bool SharesPress(Visual source) => source is DrawerScrim;
        protected override bool GrabImmediately(Visual source) =>
            owner.State.IsAnimationRunning && owner._sheet is { IsHitTestVisible: true } sheet
            && (source == sheet || sheet.IsVisualAncestorOf(source));

        protected override void Begin() => owner._attachedState!.BeginDrag(this, owner);
        protected override void DragBy(float deltaPx) => owner._attachedState!.DragBy(deltaPx);
        protected override void End(float velocityPx, bool detached)
        {
            if (detached) owner._attachedState!.CancelDrag();
            else _ = owner._attachedState!.EndDrag(velocityPx);
        }
    }

    private NavigationDrawerLayout? _layout;
    private ContentPresenter? _sheet;
    private IDisposable? _pendingFocus;
    private AnimationChildScope? _effects;

    protected NavigationDrawer()
    {
        if (this is DismissibleNavigationDrawer drawer) _drag = new DrawerDrag(drawer);
        AddHandler(KeyUpEvent, EscapeUp);
    }
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        _drag?.Cancel();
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
        _effects = AnimationScope.CreateAttachment(this, "Drawer effects");
        AttachState();
    }
    protected override void OnLoaded(RoutedEventArgs e)
    {
        // LaunchedEffect(isOpen) also runs at the initial composition. The
        // template destinations are now available, before any animation tick.
        if (_attachedState?.IsOpen == true && _sheet?.IsKeyboardFocusWithin != true)
            FocusFirstDestination();
        base.OnLoaded(e);
    }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _drag?.Cancel();
        if (_attachedState is { } state) { state.PropertyChanged -= StateChanged; state.Detach(this); }
        _attachedState = null;
        _effects?.Dispose();
        _pendingFocus = null;
        _effects = null;
        base.OnDetachedFromVisualTree(e);
    }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == DismissibleNavigationDrawer.StateProperty) AttachState();
        if (change.Property == DismissibleNavigationDrawer.GesturesEnabledProperty
            || change.Property == DismissibleNavigationDrawer.IsSwipeEnabledProperty || change.Property == FlowDirectionProperty)
            _drag?.ConfigurationChanged(_effects);
        if (change.Property == IsEffectivelyEnabledProperty) _drag?.Cancel();
        if (change.Property == ModalNavigationDrawer.ScrimBrushProperty) _layout?.InvalidateArrange();
    }
    private void AttachState()
    {
        if (!this.IsAttachedToVisualTree() || _attachedState == AnimatedState) return;
        _drag?.Cancel();
        if (_attachedState is { } old) { old.PropertyChanged -= StateChanged; old.Detach(this); }
        _attachedState = AnimatedState;
        if (_attachedState is { } state) { state.Attach(this); state.PropertyChanged += StateChanged; }
        _layout?.InvalidateArrange();
        UpdateDrawerFocus();
    }
    private void StateChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        _layout?.InvalidateArrange();
        if (e.Property == DrawerState.IsOpenProperty) UpdateDrawerFocus();
    }
    private void UpdateDrawerFocus()
    {
        _pendingFocus?.Dispose();
        _pendingFocus = null;
        if (!IsLoaded || _effects is not { } scope || _attachedState?.IsOpen != true) return;

        // LaunchedEffect(isOpen) sees an animation settling in this frame. A snap
        // between frames waits for the next composition.
        _pendingFocus = scope.ScheduleFrameCommit(FocusFirstDestination);
    }
    private void FocusFirstDestination()
    {
        _pendingFocus = null;
        _sheet?.GetVisualDescendants().OfType<Control>()
            .FirstOrDefault(c => c.Focusable && c.IsEffectivelyVisible && c.IsEffectivelyEnabled)?.Focus();
    }
    private void EscapeUp(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && AnimatedState is { IsOpen: true } state && _sheet is not null
            && e.Source is Visual source && (_sheet == source || _sheet.IsVisualAncestorOf(source)))
        { _ = state.CloseAsync(); e.Handled = true; }
    }
    internal void Dismiss(bool fromScrim)
    {
        if (AnimatedState is { IsOpen: true } state
            && (!fromScrim || this is ModalNavigationDrawer { GesturesEnabled: true })
            && state.Confirm(DrawerValue.Closed))
            _ = state.CloseAsync();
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
    public static readonly StyledProperty<bool> IsSwipeEnabledProperty = AvaloniaProperty.Register<DismissibleNavigationDrawer, bool>(nameof(IsSwipeEnabled), true);
    /// <summary>Set false to leave drag input with the content while keeping scrim clicks available.</summary>
    public bool IsSwipeEnabled { get => GetValue(IsSwipeEnabledProperty); set => SetValue(IsSwipeEnabledProperty, value); }
    public DrawerState State { get => GetValue(StateProperty); set => SetValue(StateProperty, value ?? throw new ArgumentNullException(nameof(value))); }
    /// <summary>Controls horizontal swipes and modal scrim dismissal.</summary>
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
    private IPointer? _pressedPointer;
    private Rect _tapBounds;
    private bool _tapPending;

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (e.GetCurrentPoint(this).Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonPressed) return;
        e.Handled = true;
        if (_pressedPointer is not null) return;

        e.Pointer.Capture(this);
        if (e.Pointer.Captured != this) return;
        var tolerance = Application.Current?.PlatformSettings?.GetTapSize(e.Pointer.Type) ?? new Size(4, 4);
        _tapBounds = new Rect(e.GetPosition(null), default(Size)).Inflate(new Thickness(tolerance.Width, tolerance.Height));
        _pressedPointer = e.Pointer;
        _tapPending = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_pressedPointer == e.Pointer && !_tapBounds.ContainsExclusive(e.GetPosition(null)))
            _tapPending = false;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_pressedPointer != e.Pointer) return;
        var invoke = _tapPending && e.InitialPressMouseButton == MouseButton.Left
            && _tapBounds.ContainsExclusive(e.GetPosition(null))
            && new Rect(Bounds.Size).Contains(e.GetPosition(this));
        _pressedPointer = null;
        _tapPending = false;
        e.Handled = true;
        if (e.Pointer.Captured == this) e.Pointer.Capture(null);
        if (invoke) this.FindAncestorOfType<NavigationDrawer>()?.Dismiss(true);
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        if (_pressedPointer == e.Pointer)
        {
            _pressedPointer = null;
            _tapPending = false;
        }
        base.OnPointerCaptureLost(e);
    }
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
