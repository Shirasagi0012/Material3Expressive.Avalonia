using System.ComponentModel;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Primitives.PopupPositioning;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ComposeAnimation;
using ComposeAnimation.Runtime;
using Material3Expressive.Foundation.Rendering;

namespace Material3Expressive.Components;

/// <summary>Hosts an anchor and presents its tooltip using the fixed Compose desktop behavior.</summary>
public class TooltipBox : ContentControl
{
    internal static readonly StyledProperty<Foundation.Motion.SpringSpec?> ScaleAnimationProperty =
        AvaloniaProperty.Register<TooltipBox, Foundation.Motion.SpringSpec?>(nameof(ScaleAnimation));
    internal Foundation.Motion.SpringSpec? ScaleAnimation { get => GetValue(ScaleAnimationProperty); set => SetValue(ScaleAnimationProperty, value); }
    internal static readonly StyledProperty<Foundation.Motion.SpringSpec?> OpacityAnimationProperty =
        AvaloniaProperty.Register<TooltipBox, Foundation.Motion.SpringSpec?>(nameof(OpacityAnimation));
    internal Foundation.Motion.SpringSpec? OpacityAnimation { get => GetValue(OpacityAnimationProperty); set => SetValue(OpacityAnimationProperty, value); }


    public static readonly StyledProperty<object?> TooltipProperty = AvaloniaProperty.Register<TooltipBox, object?>(nameof(Tooltip));
    public static readonly StyledProperty<IDataTemplate?> TooltipTemplateProperty = AvaloniaProperty.Register<TooltipBox, IDataTemplate?>(nameof(TooltipTemplate));
    public static readonly StyledProperty<TooltipState?> StateProperty = AvaloniaProperty.Register<TooltipBox, TooltipState?>(nameof(State));
    public static readonly StyledProperty<TooltipAnchorPosition> AnchorPositionProperty = AvaloniaProperty.Register<TooltipBox, TooltipAnchorPosition>(nameof(AnchorPosition));
    public static readonly StyledProperty<double> SpacingProperty = AvaloniaProperty.Register<TooltipBox, double>(nameof(Spacing));
    public static readonly StyledProperty<ITooltipPositionProvider?> PositionProviderProperty = AvaloniaProperty.Register<TooltipBox, ITooltipPositionProvider?>(nameof(PositionProvider));
    public static readonly StyledProperty<bool> EnableUserInputProperty = AvaloniaProperty.Register<TooltipBox, bool>(nameof(EnableUserInput), true);
    public static readonly StyledProperty<TimeSpan> LongPressDurationProperty = AvaloniaProperty.Register<TooltipBox, TimeSpan>(
        nameof(LongPressDuration), TooltipDefaults.LongPressDuration, validate: value => value >= TimeSpan.Zero);
    public static readonly StyledProperty<bool> HasActionProperty = AvaloniaProperty.Register<TooltipBox, bool>(nameof(HasAction));

    public object? Tooltip { get => GetValue(TooltipProperty); set => SetValue(TooltipProperty, value); }
    public IDataTemplate? TooltipTemplate { get => GetValue(TooltipTemplateProperty); set => SetValue(TooltipTemplateProperty, value); }
    public TooltipState State { get => GetValue(StateProperty) ?? _implicitState; set => SetValue(StateProperty, value); }
    public TooltipAnchorPosition AnchorPosition { get => GetValue(AnchorPositionProperty); set => SetValue(AnchorPositionProperty, value); }
    public double Spacing { get => GetValue(SpacingProperty); set => SetValue(SpacingProperty, value); }
    public ITooltipPositionProvider? PositionProvider { get => GetValue(PositionProviderProperty); set => SetValue(PositionProviderProperty, value); }
    public bool EnableUserInput { get => GetValue(EnableUserInputProperty); set => SetValue(EnableUserInputProperty, value); }
    /// <summary>Touch/pen hold time, captured at the start of each gesture. Defaults to the Core desktop 500ms.</summary>
    public TimeSpan LongPressDuration { get => GetValue(LongPressDurationProperty); set => SetValue(LongPressDurationProperty, value); }
    public bool HasAction { get => GetValue(HasActionProperty); set => SetValue(HasActionProperty, value); }

    /// <summary>An outside click requests dismissal. With a handler, the application owns dismissal.</summary>
    public event EventHandler? DismissRequested;

    private readonly TooltipState _implicitState = new(isPersistent: false);
    private readonly Popup _popup;
    private readonly TooltipPresenter _presenter = new();
    private readonly Border _layer;
    private Grid? _root;
    private TopLevel? _topLevel;
    private AnimationChildScope? _stateScope;
    private AnimationChildScope? _hoverScope;
    private AnimationChildScope? _gestureScope;
    private TooltipState? _activeState;
    private Transition<bool>? _transition;
    private Transition<bool>.DeferredAnimation<float>? _scaleAnimation, _opacityAnimation;
    private Transition<bool>.TransitionAnimationState<float>? _scaleChannel, _opacityChannel;
    private IDisposable? _scaleSubscription, _opacitySubscription;
    private TransitionPreparationLease? _configurationPending;
    private AnimationVector? _heldScaleVelocity, _heldOpacityVelocity;
    private bool _hasHeldAppearance;
    private float _scale = .8f, _alpha;
    private bool _receivedKeyboardFocus;
    private IPointer? _heldPointer;
    private CancellationTokenSource? _press;
    private TaskCompletionSource? _release;
    private bool _longPressed;
    private Size _lastWindowSize;
    private readonly TooltipAnchor _anchor;
    private TooltipAnchorPosition? _caretPosition;

    internal bool IsPresented => _popup.IsOpen;
    internal Control Presentation => _layer;
    internal float AppearanceScale => _scale;
    internal float AppearanceAlpha => _alpha;

    public TooltipBox()
    {
        _anchor = new TooltipAnchor(this, () => UpdatePosition());
        _layer = new Border { Child = _presenter, ClipToBounds = false, RenderTransformOrigin = RelativePoint.Center };
        // graphicsLayer alpha applies once to the whole surface, including overlapping children.
        var presentationRoot = new Border { Child = _layer };
        RenderOptions.SetRequiresFullOpacityHandling(presentationRoot, true);
        _popup = new Popup { Child = presentationRoot, ShouldUseOverlayLayer = true, IsLightDismissEnabled = false,
            TakesFocusFromNativeControl = false, Placement = PlacementMode.Custom,
            CustomPopupPlacementCallback = PlacePopup };
        _popup.Styles.Add(new Style(selector => selector.OfType<OverlayPopupHost>())
            { Setters = { new Setter(ClipToBoundsProperty, false) } });
        _popup.Styles.Add(new Style(selector => selector.OfType<OverlayPopupHost>().Template().OfType<LayoutTransformControl>())
            { Setters = { new Setter(ClipToBoundsProperty, false) } });
        LogicalChildren.Add(_popup);
        _presenter.Bind(ContentPresenter.ContentProperty, this.GetObservable(TooltipProperty));
        _presenter.Bind(ContentPresenter.ContentTemplateProperty, this.GetObservable(TooltipTemplateProperty));
        AddHandler(PointerPressedEvent, OnAnchorPressed, RoutingStrategies.Tunnel, true);
        AddHandler(PointerReleasedEvent, OnAnchorReleased, RoutingStrategies.Tunnel, true);
        AddHandler(PointerCaptureLostEvent, OnAnchorCaptureLost, RoutingStrategies.Direct, true);
        AddHandler(GotFocusEvent, OnAnchorFocused, RoutingStrategies.Bubble, true);
        AddHandler(LostFocusEvent, OnAnchorLostFocus, RoutingStrategies.Bubble, true);
        AddHandler(KeyDownEvent, OnAnchorKey, RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, OnAnchorKey, RoutingStrategies.Tunnel);
        LayoutUpdated += (_, _) => UpdatePosition();
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        _popup.Close();
        _root?.Children.Remove(_popup);
        base.OnApplyTemplate(e);
        _root = e.NameScope.Find<Grid>("PART_Root");
        _root?.Children.Add(_popup);
        UpdatePresentation();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        // TooltipScopeImpl is remembered without a positionProvider key in the pinned source.
        _caretPosition = PositionProvider is null ? AnchorPosition
            : (PositionProvider as TooltipDefaults.PositionProvider)?.Position;
        _topLevel = TopLevel.GetTopLevel(this);
        _anchor.Attach();
        _topLevel?.AddHandler(PointerPressedEvent, OnOutsidePressed, RoutingStrategies.Tunnel, true);
        AttachState();
        // The owner's Window template establishes the popup layer during its first layout.
        Dispatcher.UIThread.Post(() => { if (this.IsAttachedToVisualTree()) { ApplyTemplate(); UpdatePresentation(); } });
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _anchor.Detach();
        _topLevel?.RemoveHandler(PointerPressedEvent, OnOutsidePressed); _topLevel = null;
        ReleasePointer();
        DetachState();
        _popup.Close();
        _receivedKeyboardFocus = false;
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TooltipProperty)
        {
            if (change.OldValue is ILogical old) LogicalChildren.Remove(old);
            if (change.NewValue is ILogical child) LogicalChildren.Add(child);
        }
        if (change.Property == StateProperty && this.IsAttachedToVisualTree())
        {
            ReleasePointer(); DetachState(); AttachState();
        }
        if (change.Property == ScaleAnimationProperty || change.Property == OpacityAnimationProperty) ConfigureMotion();
        if (change.Property == EnableUserInputProperty && !EnableUserInput)
        {
            ReleasePointer();
            _hoverScope?.Dispose(); _hoverScope = null;
            _gestureScope?.Dispose(); _gestureScope = null;
        }
        if (change.Property == AnchorPositionProperty || change.Property == SpacingProperty || change.Property == PositionProviderProperty
            || change.Property == FlowDirectionProperty) UpdatePosition(force: true);
    }

    private void AttachState()
    {
        _activeState = State;
        var motion = AnimationScope.Get(this);
        var scope = _stateScope = motion.CreateChild("Tooltip state");
        _activeState.DelayScope = scope;
        ScaledLayerClip.Bind(scope, _layer);
        var transition = _transition = new Transition<bool>(_activeState.Transition, "Tooltip appearance");
        transition.PropertyChanged += OnTransitionChanged;
        ConfigureMotion();
        _ = scope.Launch(ct => transition.RunFrameCommittedAsync(scope, ct), "Tooltip transition");
        UpdatePresentation();
    }

    private void ConfigureMotion()
    {
        if (_transition is not { } transition || _stateScope is not { } scope || scope.Lifetime.IsCancellationRequested) return;
        if (ScaleAnimation is null || OpacityAnimation is null)
        {
            // Keep TooltipState unfinished while theme inputs are temporarily unavailable.
            // The reservation is lifecycle readiness, not an alternative animation curve.
            _configurationPending ??= transition.BeginPreparation();
            if (_scaleChannel is not null && _opacityChannel is not null)
            {
                _heldScaleVelocity = AnimationVector.From(_scaleChannel.VelocityVector);
                _heldOpacityVelocity = AnimationVector.From(_opacityChannel.VelocityVector);
                _hasHeldAppearance = true;
                _scaleSubscription?.Dispose(); _opacitySubscription?.Dispose();
                _scaleAnimation?.Dispose(); _opacityAnimation?.Dispose();
                _scaleChannel = _opacityChannel = null;
            }
            return;
        }
        if (_scaleChannel is not null) return;
        _scaleAnimation = transition.CreateDeferredAnimation(new FloatConverter(), "Tooltip scale");
        _opacityAnimation = transition.CreateDeferredAnimation(new FloatConverter(), "Tooltip alpha");
        _scaleChannel = _hasHeldAppearance
            ? _scaleAnimation.Animate(_ => Spec(ScaleAnimation!.Value), _scale, _heldScaleVelocity, visible => visible ? 1f : .8f)
            : _scaleAnimation.Animate(_ => Spec(ScaleAnimation!.Value), visible => visible ? 1f : .8f);
        _opacityChannel = _hasHeldAppearance
            ? _opacityAnimation.Animate(_ => Spec(OpacityAnimation!.Value), _alpha, _heldOpacityVelocity, visible => visible ? 1f : 0f)
            : _opacityAnimation.Animate(_ => Spec(OpacityAnimation!.Value), visible => visible ? 1f : 0f);
        _scaleSubscription = scope.SubscribeValue(_scaleChannel, value => { _scale = value; UpdateAppearance(); });
        _opacitySubscription = scope.SubscribeValue(_opacityChannel, value => { _alpha = value; UpdateAppearance(); });
        _configurationPending?.Dispose(); _configurationPending = null;
        _hasHeldAppearance = false; _heldScaleVelocity = _heldOpacityVelocity = null;
    }

    private static SpringSpec<float> Spec(Foundation.Motion.SpringSpec spec) =>
        new(spec.DampingRatio, spec.Stiffness, .01f);

    private void DetachState()
    {
        _hoverScope?.Dispose(); _hoverScope = null;
        _gestureScope?.Dispose(); _gestureScope = null;
        if (_transition is not null) _transition.PropertyChanged -= OnTransitionChanged;
        if (_activeState is not null)
        {
            _activeState.OnDispose();
            _activeState.DelayScope = null;
        }
        _stateScope?.Dispose(); _stateScope = null;
        _transition?.Dispose(); _transition = null;
        _configurationPending = null;
        _scaleChannel = _opacityChannel = null; _scaleAnimation = _opacityAnimation = null;
        _scaleSubscription = _opacitySubscription = null;
        _hasHeldAppearance = false; _heldScaleVelocity = _heldOpacityVelocity = null;
        _activeState = null;
    }

    private void OnTransitionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(Transition<bool>.TargetState) or nameof(Transition<bool>.CurrentState))
            UpdatePresentation();
    }

    private void UpdatePresentation()
    {
        if (_root is null || _topLevel is null || _transition is null) return;
        // BasicTooltipBox composes a popup when it observes the request. The public
        // target can already be true at a timer deadline between composition frames.
        if (_transition.CurrentState || _transition.TargetState)
        {
            _popup.PlacementTarget = this;
            if (!_popup.IsOpen) _popup.Open();
            UpdatePosition();
        }
        else _popup.Close();
    }

    private void UpdateAppearance()
    {
        _layer.Opacity = _alpha;
        _layer.RenderTransform = new ScaleTransform(_scale, _scale);
    }

    private void UpdatePosition(bool force = false)
    {
        if (!_popup.IsOpen || _topLevel is null) return;
        var bounds = TooltipAnchor.BoundsInWindow(this, _topLevel);
        if (_lastWindowSize != _topLevel.ClientSize) force = true;
        _lastWindowSize = _topLevel.ClientSize;
        if (force) _popup.PlacementRect = null;
        _popup.PlacementRect = bounds;
    }

    private void PlacePopup(CustomPopupPlacement placement)
    {
        var topLevel = _topLevel!;
        var density = topLevel.RenderScaling;
        int Pixel(double dip) => (int)MathF.Floor((float)(dip * density) + .5f);
        var bounds = TooltipAnchor.BoundsInWindow(this, topLevel);
        var anchor = new PixelRect(Pixel(bounds.Left), Pixel(bounds.Top), Pixel(bounds.Width), Pixel(bounds.Height));
        var provider = PositionProvider ?? TooltipDefaults.CreatePositionProvider(AnchorPosition, Spacing, density);
        var point = provider.CalculatePosition(anchor, new(Pixel(topLevel.ClientSize.Width), Pixel(topLevel.ClientSize.Height)),
            FlowDirection == FlowDirection.RightToLeft, new(Pixel(placement.PopupSize.Width), Pixel(placement.PopupSize.Height)));
        _presenter.SetValue(TooltipCaret.PlacementProperty, new TooltipCaretPlacement(anchor,
            new(Pixel(topLevel.ClientSize.Width), Pixel(topLevel.ClientSize.Height)), point,
            _caretPosition, FlowDirection == FlowDirection.RightToLeft, density));
        // Avalonia mirrors anchor/gravity after the callback. Undo only that positioning mirror;
        // tooltip content still inherits the requested layout direction.
        var rtl = FlowDirection == FlowDirection.RightToLeft;
        placement.AnchorRectangle = new Rect(point.X / density, point.Y / density, 0, 0);
        placement.Anchor = rtl ? PopupAnchor.TopRight : PopupAnchor.TopLeft;
        placement.Gravity = rtl ? PopupGravity.BottomLeft : PopupGravity.BottomRight;
        placement.ConstraintAdjustment = PopupPositionerConstraintAdjustment.None;
    }

    private void OnOutsidePressed(object? sender, PointerPressedEventArgs e)
    {
        if (!_popup.IsOpen || !_activeState!.IsVisible || _layer.Bounds.Contains(e.GetPosition(_layer))) return;
        if (DismissRequested is { } callback) callback(this, EventArgs.Empty);
        else _activeState.Dismiss();
        // Core's nonfocusable Popup passes the same press on to the underlying anchor/content.
    }

    protected override void OnPointerEntered(PointerEventArgs e)
    {
        base.OnPointerEntered(e);
        if (EnableUserInput && e.Pointer.Type == PointerType.Mouse && _stateScope is { } parent
            && !parent.Lifetime.IsCancellationRequested)
        {
            // Core owns hover shows inside the mouse pointerInput coroutineScope. Disabling
            // that modifier cancels these requests without cancelling application/focus shows.
            var scope = _hoverScope ??= parent.CreateChild("Tooltip hover input");
            _ = scope.Launch(ct => State.ShowAsync(MutatePriority.UserInput, ct), "Tooltip hover");
        }
    }
    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        if (EnableUserInput && e.Pointer.Type == PointerType.Mouse && !State.IsPersistent) State.Dismiss();
    }
    private void ShowFromInput(MutatePriority priority)
    {
        if (_stateScope is { } scope && !scope.Lifetime.IsCancellationRequested)
            _ = scope.Launch(ct => State.ShowAsync(priority, ct), "Tooltip input");
    }

    private void OnAnchorFocused(object? sender, RoutedEventArgs e)
    {
        if (!EnableUserInput) return;
        _receivedKeyboardFocus = true; ShowFromInput(MutatePriority.PreventUserInput);
    }
    private void OnAnchorLostFocus(object? sender, RoutedEventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (EnableUserInput && !IsKeyboardFocusWithin && _receivedKeyboardFocus && State.IsVisible)
            { _receivedKeyboardFocus = false; State.Dismiss(); }
        });
    }
    private void OnAnchorKey(object? sender, KeyEventArgs e)
    {
        if (!EnableUserInput || !State.IsVisible) return;
        // Pinned Core consumes Tab for hasAction, but its Popup is still nonfocusable.
        if (HasAction && e.Key == Key.Tab) e.Handled = true;
        if (e.Key == Key.Escape && e.RoutedEvent == KeyDownEvent)
        { _receivedKeyboardFocus = false; State.Dismiss(); e.Handled = true; }
    }

    private void OnAnchorPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!EnableUserInput || e.Pointer.Type is not (PointerType.Touch or PointerType.Pen) || _heldPointer is not null
            || _stateScope is not { } parent || parent.Lifetime.IsCancellationRequested) return;
        var scope = _gestureScope ??= parent.CreateChild("Tooltip touch input");
        _heldPointer = e.Pointer;
        var press = _press = new CancellationTokenSource();
        var release = _release = new TaskCompletionSource();
        var state = State;
        _ = scope.Launch(async ct =>
        {
            using var delay = CancellationTokenSource.CreateLinkedTokenSource(ct, press.Token);
            if (!await scope.DelayAsync(LongPressDuration, delay.Token)) return;
            _longPressed = true;
            try { await state.ShowAsync(MutatePriority.PreventUserInput, ct); }
            finally
            {
                if (state.IsVisible)
                {
                    // A removed pointerInput cancels its flow collector. PreventUserInput's
                    // state cleanup does not dismiss; keep that distinction from an ordinary up.
                    if (!ct.IsCancellationRequested && await scope.WaitForSignalAsync(release.Task, ct))
                        state.Dismiss();
                }
            }
        }, "Tooltip long press");
    }
    private void OnAnchorReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (e.Pointer != _heldPointer) return;
        if (_longPressed) e.Handled = true;
        ReleasePointer();
    }
    private void OnAnchorCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        if (e.Pointer == _heldPointer) ReleasePointer();
    }
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (e.Pointer == _heldPointer && !new Rect(Bounds.Size).Contains(e.GetPosition(this))) ReleasePointer();
    }
    private void ReleasePointer()
    {
        _heldPointer = null; _longPressed = false;
        _press?.Cancel(); _press?.Dispose(); _press = null;
        _release?.TrySetResult(); _release = null;
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new TooltipBoxPeer(this);
    private sealed class TooltipBoxPeer(TooltipBox owner) : ControlAutomationPeer(owner), IInvokeProvider
    {
        public void Invoke() { if (owner.EnableUserInput) owner.ShowFromInput(MutatePriority.Default); }
    }
}

internal sealed class TooltipPresenter : ContentPresenter
{
    public TooltipPresenter()
    {
        AutomationProperties.SetLiveSetting(this, AutomationLiveSetting.Assertive);
        AutomationProperties.SetName(this, "tooltip");
    }
    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);
    private sealed class Peer(TooltipPresenter owner) : ControlAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.ToolTip;
    }
}
