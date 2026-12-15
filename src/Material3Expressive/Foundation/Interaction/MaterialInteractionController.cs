using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.VisualTree;
using Avalonia.Threading;
using ComposeAnimation;
using ComposeAnimation.Runtime;
using SmoothScroll.Avalonia.Interaction;

namespace Material3Expressive.Foundation.Interaction;

/// <summary>
/// Everything Material specifies about interaction feedback, hosted on any control.
/// </summary>
/// <remarks>
/// Avalonia's pseudo-classes can say which state a control is in but not how it got there, and
/// Material cares about the transition: the fades are asymmetric, press feedback starts where the
/// pointer went down, and the shape morph has to survive being interrupted. This owns all of that,
/// so a component only has to say what colour and shape it is.
/// <para>
/// Layers draw in the order used by the current Material 3 ripple node — content, press ripples,
/// then the non-press state layer — from the MaterialSurface overlay, which attaches here through
/// <see cref="Attach" />. The colour is the surface's styled StateLayerBrush (the styles own "what
/// colour"; this controller owns "how opaque, and when"), matching upstream where the state layer
/// and ripple ink share the content colour.
/// </para>
/// <para>
/// Upstream strips a solid colour's ambient alpha and replaces it with the state alpha
/// (Ripple.kt: <c>color.copy(alpha = animatedAlpha)</c>), so a solid brush's own opacity is removed
/// before the controller's quantized opacity is applied.
/// </para>
/// </remarks>
internal sealed partial class MaterialInteractionController
{
    private readonly Control _owner;
    private AnimationChildScope? _motion;
    private readonly List<RippleAnimation> _ripples = [];
    private readonly List<InteractionState> _interactions = [];
    private readonly SolidColorBrush _alphaReplacedBrush = new();

    private Animatable<float>? _stateLayerAlpha;
    private IDisposable? _stateLayerSubscription;
    private IInteractionPresenter? _presenter;
    private InteractionState _interaction;
    private InteractionState _shownInteraction;
    private MaterialInteractionEvent? _shownSourceInteraction;
    private Point? _keyboardPressCenter;
    private IPointer? _pressedPointer;
    private bool _enabledUnderPointer;
    private bool _indicationFocused = true;
    private bool _indicationMeasured;
    private IDisposable? _pendingMeasure;

    // clickable without a remembered source creates its indication on first input.
    internal bool LazyIndication { get; set; }

    internal MaterialInteractionController(Control owner)
    {
        _owner = owner ?? throw new ArgumentNullException(nameof(owner));

        _owner.PointerEntered += (_, e) =>
        {
            InitializeIndication();
            _keyboardPressCenter = new Rect(_owner.Bounds.Size).Center;
            PendingHover = HoverCheck.None;
            // PointerOverPreProcessor.SceneInvalidated repeats the hit test after
            // enabling a control, even when the mouse never left Clickable's path.
            var stationary = _enabledUnderPointer && e.Timestamp == 0 &&
                e.GetCurrentPoint(_owner).Properties == PointerPointProperties.None;
            _enabledUnderPointer = false;
            if (stationary || !ObservedInput.HasFlag(InteractionState.Hovered)) return;
            if (e.Pointer.Type == PointerType.Mouse &&
                e.GetCurrentPoint(_owner).Properties.PointerUpdateKind == PointerUpdateKind.LeftButtonPressed &&
                MaterialInputMode.For(_owner) is { HasMousePosition: false })
                PendingHover = HoverCheck.FirstPress;
            else
                Set(InteractionState.Hovered, true);
        };
        _owner.PointerExited += (_, e) =>
        {
            _keyboardPressCenter = new Rect(_owner.Bounds.Size).Center;
            // Avalonia 12 suppresses pointer-over when an implicitly captured template part
            // differs from the current hit target. A resizing thumb can cause that while the
            // pointer has stayed inside. Compose hoverable observes the owner's bounds.
            if (_pressedPointer?.Captured is Visual captured
                && (ReferenceEquals(captured, _owner) || _owner.IsVisualAncestorOf(captured))
                && new Rect(_owner.Bounds.Size).Contains(e.GetPosition(_owner))) return;
            PendingHover = HoverCheck.None;
            Set(InteractionState.Hovered, false);
        };
        _owner.AddHandler(InputElement.PointerMovedEvent, OnPointerMoved,
            RoutingStrategies.Tunnel, handledEventsToo: true);
        // The native class handler requests focus first. Observe the press afterwards (including
        // handled events), matching Desktop clickable's Focus -> Press interaction order.
        _owner.AddHandler(
            InputElement.PointerPressedEvent,
            OnPointerPressed,
            RoutingStrategies.Bubble,
            handledEventsToo: true);
        _owner.AddHandler(
            InputElement.PointerReleasedEvent,
            OnPointerReleased,
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
        _owner.AddHandler(
            InputElement.KeyDownEvent,
            OnKeyDown,
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
        _owner.AddHandler(
            InputElement.KeyUpEvent,
            OnKeyUp,
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
        _owner.PointerCaptureLost += (_, _) => { _pressedPointer = null; EndPress(cancelled: true); };
        _owner.AddHandler(InputElement.GotFocusEvent, OnGotFocus,
            RoutingStrategies.Bubble, handledEventsToo: true);
        _owner.AttachedToVisualTree += (_, _) => MaterialInputMode.For(_owner);
        _owner.LostFocus += (_, _) =>
        {
            CancelSourceKeyPresses();
            EndPress(cancelled: true);
            Set(InteractionState.Focused, false);
        };
        _owner.DetachedFromLogicalTree += OnDetachedFromLogicalTree;
        _owner.PropertyChanged += (_, change) =>
        {
            if (change.Property == InputElement.IsEffectivelyEnabledProperty
                || change.Property == MaterialInteraction.IsInteractiveProperty)
            {
                if (!IsEnabled)
                {
                    ClearInputInteractions(finishRipples: true, deferStateLayer: true);
                }
                else if (change.Property == InputElement.IsEffectivelyEnabledProperty)
                {
                    _enabledUnderPointer = IsAlreadyUnderPointer();
                }
                NotifyInteractionChanged(deferShape: !IsEnabled);
            }
            else if (change.Property == MaterialInteraction.FocusFeedbackProperty)
                ResetRippleForFocusFeedback();
            else
                _presenter?.UpdateElevation(_owner, this, updateInteraction: _source is null, change.Property);
        };
    }

    // A disabled element cannot observe the mouse moving away. Query the
    // current unfiltered hit once on enable, including occlusion by siblings.
    private bool IsAlreadyUnderPointer()
    {
        if (_owner.IsPointerOver || TopLevel.GetTopLevel(_owner) is not { IsPointerOver: true } root ||
            LastPointerPosition(root) is not { } position) return false;
        var hit = root.InputHitTest(root.PointToClient(position), enabledElementsOnly: false);
        return ReferenceEquals(hit, _owner) || hit is Visual visual && _owner.IsVisualAncestorOf(visual);
    }

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_LastPointerPosition")]
    private static extern PixelPoint? LastPointerPosition(TopLevel root);

    /// <summary>The attached presenter's shared frame clock and cancellation lifetime.</summary>
    internal AnimationChildScope? Motion => _motion;

    /// <summary>Which interactions the owner is currently under.</summary>
    internal InteractionState Interaction => _interaction;
    // Chip.kt chooses the last active interaction, retaining its outgoing identity.
    internal InteractionState LastInteraction => _interactions.LastOrDefault();
    internal InteractionState LastPressHoverOrFocus => _interactions.LastOrDefault(state => state is
        InteractionState.Pressed or InteractionState.Hovered or InteractionState.Focused);
    internal event Action? Changed;
    internal bool IsEnabled => _owner.IsEffectivelyEnabled && MaterialInteraction.GetIsInteractive(_owner);

    internal Control? Presenter => _presenter?.Visual;

    /// <summary>The state layer's current opacity, mid-fade included.</summary>
    internal double StateLayerOpacity => _stateLayerAlpha?.Value ?? 0;

    /// <summary>How many ripples are currently alive (test observation point).</summary>
    internal int RippleCount => _ripples.Count;

    /// <summary>Whether the ripple is clipped to the owner's bounds. Bounded is the M3 default.</summary>
    internal bool IsRippleBounded { get; set; } = true;

    /// <summary>
    /// An explicit ripple radius in device-independent pixels, or null to derive it from the
    /// interaction area's size.
    /// </summary>
    internal double? RippleRadius { get; set; }

    // Switch deliberately follows its resizing/moving thumb instead of freezing the local
    // unbounded center from the first draw. Other callers retain the fixed Compose behavior.
    internal bool RippleFollowsPresenterCenter { get; set; }

    // Components with an upstream MappedInteractionSource can supply its mapping while
    // retaining this controller's input, ripple and lifecycle implementation.
    internal Func<Point, Point>? PressPositionMapper { get; set; }

    // Components select the native signals represented by their modifiers.
    // This leaves explicit interactions from an external source untouched.
    internal InteractionState ObservedInput { get; set; } =
        InteractionState.Hovered | InteractionState.Focused | InteractionState.Pressed;

    /// <summary>
    /// Attaches the template's MaterialSurface as the render front-end, returning the lease that
    /// detaches it. A second attach replaces the first; a disposed lease stops its surface from
    /// drawing controller state (template-replacement protection).
    /// </summary>
    internal IDisposable Attach(IInteractionPresenter presenter)
    {
        ArgumentNullException.ThrowIfNull(presenter);
        if (_presenter is not null && !ReferenceEquals(_presenter, presenter))
            ResetAnimations();
        _presenter = presenter;
        if (_motion is null || _motion.Lifetime.IsCancellationRequested)
            _motion = AnimationScope.CreateAttachment(_owner, "Interaction motion");
        var inputMode = MaterialInputMode.For(_owner);
        if (_owner.IsFocused && !_interaction.HasFlag(InteractionState.Focused))
            _indicationFocused = inputMode?.IsKeyboard ?? true;
        Set(InteractionState.Focused, _owner.IsFocused);
        UpdateStateLayer();
        // Sync the state the surface missed before attaching (e.g. an already-hovered template
        // swap), so the first frame paints the right thing.
        NotifyInteractionChanged();
        return new PresenterLease(this, presenter);
    }

    private void Detach(IInteractionPresenter presenter)
    {
        if (ReferenceEquals(_presenter, presenter))
        {
            ResetAnimations();
            _presenter = null;
            ClearInputInteractions();
            // A replacement hit target under the mouse may never get a native Enter.
            // Merely disabling the same node keeps Core's hasEntered until an Exit.
            if (_owner.IsPointerOver) PendingHover = HoverCheck.NewTarget;
        }
    }

    private void ResetAnimations()
    {
        PendingHover = HoverCheck.None;
        _indicationMeasured = false;
        _pendingMeasure?.Dispose();
        _pendingMeasure = null;
        _presenter?.ResetMotion();
        var motion = _motion;
        _motion = null;
        motion?.Dispose();
        _stateLayerAlpha = null;
        _stateLayerSubscription = null;
        _shownInteraction = InteractionState.None;
        _shownSourceInteraction = null;
        foreach (var ripple in _ripples.ToArray())
            ripple.Dispose();
        _ripples.Clear();
    }

    /// <summary>
    /// Draws the press ripples and the state layer over the container, in the presenter's own
    /// coordinate space.
    /// </summary>
    /// <param name="context">The presenter's drawing context.</param>
    /// <param name="brush">The state layer colour — the content colour, in Material.</param>
    /// <param name="cornerRadius">The container's corners, so the layers follow any morph.</param>
    /// <param name="size">The interaction area: the presenter's own bounds.</param>
    /// <param name="shape">Optional outline for clipping bounded feedback. Null uses the container's corners.</param>
    internal void DrawLayers(DrawingContext context, IBrush? brush, CornerRadius cornerRadius, Size size, Geometry? shape = null)
    {
        if (brush is null)
            return;

        var area = new Rect(size);
        var opacity = StateLayerOpacity;

        if (opacity <= 0 && _ripples.Count == 0)
            return;

        var composeColorBrush = WithComposeReplacedAlpha(brush);

        // New material3-ripple draws press ripples before non-press state layers. A bounded node
        // clips both to its target layout; an unbounded node deliberately clips neither.
        if (_ripples.Count > 0)
        {
            if (IsRippleBounded)
            {
                using var rippleClip = shape is null ? context.PushClip(new RoundedRect(area, cornerRadius)) : context.PushGeometryClip(shape);
                DrawRipples(context, composeColorBrush, size);
            }
            else
            {
                DrawRipples(context, composeColorBrush, size);
            }
        }

        if (opacity > 0)
        {
            if (IsRippleBounded)
            {
                using var stateClip = shape is null ? context.PushClip(new RoundedRect(area, cornerRadius)) : context.PushGeometryClip(shape);
                DrawStateLayer(context, composeColorBrush, area, opacity);
            }
            else
            {
                var radius = RippleRadius ?? RippleAnimation.EndRadius(area.Size, bounded: false);
                using (context.PushOpacity(MaterialInteractionRendering.ComposeOpacity(opacity)))
                    context.DrawEllipse(composeColorBrush, null, area.Center, radius, radius);
            }
        }
    }

    /// <summary>Sets or clears one interaction flag.</summary>
    internal void Set(InteractionState flag, bool active)
    {
        if (_source is not null && !_receivingSource)
        {
            EmitNative(flag, active);
            return;
        }
        if (active && !IsEnabled && !_receivingSource)
            return;
        var updated = active ? _interaction | flag : _interaction & ~flag;
        if (updated == _interaction)
            return;

        _interaction = updated;
        UpdateInteractionStack(flag, active);
        if (!_receivingSource) PublishNativeIndication(flag, active);
        UpdateStateLayer();
        NotifyInteractionChanged();
    }

    private void InitializeIndication()
    {
        if (!LazyIndication || _indicationMeasured || _pendingMeasure is not null ||
            Motion is not { } motion || motion.Lifetime.IsCancellationRequested) return;

        // RippleNode.onRemeasured drains every pending press together, including
        // releases from a quick tap. The presenter lease owns this first frame.
        _pendingMeasure = motion.ScheduleFrameCommit(() =>
        {
            _indicationMeasured = true;
            _pendingMeasure = null;
            _presenter?.OnInteractionFrame();
        });
    }

    /// <summary>Begins the pressed state, raising a ripple at <paramref name="origin" />.</summary>
    internal void StartPress(Point origin)
    {
        if (_source is not null && !_receivingSource)
        {
            if (IsEnabled && _nativePress is null)
            {
                _nativePress = new MaterialInteractionEvent.Press(origin);
                _source.Emit(_nativePress);
            }
            return;
        }
        if (!_receivingSource && (!IsEnabled || _interaction.HasFlag(InteractionState.Pressed)))
            return;

        Set(InteractionState.Pressed, true);

        var presenter = _presenter;
        if (presenter is null || Motion is not { } motion || motion.Lifetime.IsCancellationRequested
            || presenter.Visual.Bounds.Width <= 0 || presenter.Visual.Bounds.Height <= 0)
            return;

        // MappedInteractionSource works in physical coordinates on both sides.
        // In RTL the owner and the indicator can have different widths, even
        // when both are mirrored and the source applies no offset.
        var local = PressPositionMapper is { } map
            ? presenter.Visual.ReflectLayoutMirror(map(_owner.ReflectLayoutMirror(origin)))
            : _owner.TranslatePoint(origin, presenter.Visual) ?? origin;

        // CommonRipple finishes every older animation before adding a new press. This matters for
        // rapid taps: the old wave is allowed to complete while the new one starts independently.
        foreach (var existing in _ripples.ToArray())
            existing.Finish();

        var ripple = new RippleAnimation(
            local,
            presenter.Visual.Bounds.Size,
            motion,
            IsRippleBounded,
            RippleRadius,
            (float)Avalonia.Layout.LayoutHelper.GetLayoutScale(presenter.Visual));
        _ripples.Add(ripple);
        InitializeIndication();
        var pending = _pendingMeasure is not null;
        _ = ripple.Motion.Launch(async ct =>
        {
            try
            {
                if (pending && !await ripple.Motion.WaitForNextFrameAsync(ct)) return;
                await ripple.AnimateAsync(presenter.OnInteractionFrame, ct);
            }
            finally
            {
                _ripples.Remove(ripple);
                // Request cleanup; the scope stays registered until this operation exits.
                ripple.Dispose();
                presenter.OnInteractionFrame();
            }
        }, "Ripple playback");
    }

    /// <summary>Ends the pressed state and lets any live ripple fade out.</summary>
    internal void EndPress(bool cancelled = false)
    {
        if (_source is not null && !_receivingSource)
        {
            if (_nativePress is { } press)
            {
                _nativePress = null;
                _source.Emit(cancelled ? new MaterialInteractionEvent.CancelPress(press) : new MaterialInteractionEvent.Release(press));
            }
            return;
        }
        if (!_interaction.HasFlag(InteractionState.Pressed))
            return;

        Set(InteractionState.Pressed, false);

        foreach (var ripple in _ripples.ToArray())
            ripple.Finish();
    }

    // Core CanvasLayersComposeScene.processPress delivers Press directly. With
    // no previous mouse position, Enter follows on Move, a layout re-hit, or
    // processRelease. It must not get ahead of the click's Focus interaction.
    private enum HoverCheck { None, FirstPress, NewTarget }
    private IDisposable? _hoverFrame;
    private bool _layoutBeforeFrame;

    private HoverCheck PendingHover
    {
        get;
        set
        {
            if (field == value) return;
            _hoverFrame?.Dispose();
            _hoverFrame = null;
            _layoutBeforeFrame = false;
            if (field == HoverCheck.FirstPress) _owner.LayoutUpdated -= OnFirstPressLayout;
            if (value == HoverCheck.FirstPress) _owner.LayoutUpdated += OnFirstPressLayout;
            field = value;
        }
    }

    private void OnFirstPressLayout(object? sender, EventArgs e)
    {
        if (PendingHover != HoverCheck.FirstPress) return;
        if (_hoverFrame is not null) _layoutBeforeFrame = true;
        else RecheckHover();
    }

    private void RecheckHover()
    {
        // Capture can leave IsPointerOver true as the button moves away.
        // HitPathTracker recalculates the captured path in local coordinates.
        var root = TopLevel.GetTopLevel(_owner);
        FinishHoverCheck(root is not null && LastPointerPosition(root) is { } screen
            && root.TranslatePoint(root.PointToClient(screen), _owner) is { } position
            && new Rect(_owner.Bounds.Size).Contains(position));
    }

    private void FinishHoverCheck(bool inside)
    {
        PendingHover = HoverCheck.None;
        Set(InteractionState.Hovered, inside);
    }

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!ObservedInput.HasFlag(InteractionState.Pressed)) return;
        _keyboardPressCenter = new Rect(_owner.Bounds.Size).Center;
        // A descendant button can consume the press. Observe the owner's native class
        // handler above, rather than giving its clickable ancestor a second ripple.
        if (_owner is Button { IsPressed: false }) return;
        if (IsFromHostedPopup(e.Source)) return;
        if (IsEnabled && e.GetCurrentPoint(_owner).Properties.IsLeftButtonPressed)
        {
            _pressedPointer = e.Pointer;
            if (_owner is Button { Focusable: true, IsFocused: false } button &&
                MaterialInputMode.IsDesktopTouch(e.Pointer))
            {
                // Avalonia waits for touch release. Desktop clickable requests
                // focus on down, before emitting the press interaction.
                button.Focus(NavigationMethod.Pointer, e.KeyModifiers);
                if (_pressedPointer != e.Pointer || !button.IsPressed || !IsEnabled) return;
            }
            StartPress(e.GetPosition(_owner));
            if (PendingHover != HoverCheck.None && e.Pointer.Type == PointerType.Mouse &&
                ObservedInput.HasFlag(InteractionState.Hovered) && Motion is { } motion)
            {
                // A native editor losing focus can lay out before the first
                // composition. Core re-hits after that frame's layout. A press
                // with no layout still needs a real move or release.
                _hoverFrame ??= motion.ScheduleFrameCommit(() =>
                {
                    _hoverFrame = null;
                    if (PendingHover == HoverCheck.NewTarget) FinishHoverCheck(_owner.IsPointerOver);
                    else if (_layoutBeforeFrame) RecheckHover();
                });
            }
        }
    }

    // Input from a popup the owner hosts (a MenuItem's submenu) is routed through the owner, but the
    // popup is not inside the owner's visual bounds and its controls handle that input themselves.
    // Treating it as the owner's own press rippled every submenu parent from the clicked point.
    private bool IsFromHostedPopup(object? source) =>
        source is Visual visual && !ReferenceEquals(visual, _owner) && !_owner.IsVisualAncestorOf(visual);

    private void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        _keyboardPressCenter = new Rect(_owner.Bounds.Size).Center;
        if (PendingHover != HoverCheck.None && e.Pointer.Type != PointerType.Touch &&
            ObservedInput.HasFlag(InteractionState.Hovered) && IsEnabled && !IsFromHostedPopup(e.Source))
            FinishHoverCheck(new Rect(_owner.Bounds.Size).Contains(e.GetPosition(_owner)));
        if (!ReferenceEquals(_pressedPointer, e.Pointer)
            || new Rect(_owner.Bounds.Size).Contains(e.GetPosition(_owner)))
            return;

        // Compose clickable cancels the gesture when it leaves the interaction bounds.
        // Releasing Avalonia's owned capture also clears Button.IsPressed and its pending click.
        Set(InteractionState.Hovered, false);
        _pressedPointer = null;
        EndPress(cancelled: true);
        if (e.Pointer.Captured is Visual captured
            && (ReferenceEquals(captured, _owner) || _owner.IsVisualAncestorOf(captured)))
        {
            // Capture(null) would also send capture loss to the pending pager
            // when leaving a button before reaching the pager's touch slop.
            var pending = e.Pointer.Type == PointerType.Mouse ? null : _owner.GetVisualAncestors()
                .OfType<InputElement>()
                .FirstOrDefault(element => element is IScrollGestureSource source && source.IsWaitingForDrag(e.Pointer));
            e.Pointer.Capture(pending);
        }
    }

    private void OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (e.InitialPressMouseButton != MouseButton.Left) return;
        if (ObservedInput.HasFlag(InteractionState.Pressed))
        {
            _keyboardPressCenter = new Rect(_owner.Bounds.Size).Center;
            _pressedPointer = null;
            EndPress();
        }
        if (e.Pointer.Type == PointerType.Mouse && PendingHover == HoverCheck.FirstPress)
            FinishHoverCheck(new Rect(_owner.Bounds.Size).Contains(e.GetPosition(_owner)));
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        // Compose clickable emits a centred press for keyboard activation. Limit this bridge to
        // Button-derived owners so a space typed into an editor cannot start a ripple on its
        // surrounding container.
        if (!ObservedInput.HasFlag(InteractionState.Pressed) || _owner is not Button
            || !ReferenceEquals(e.Source, _owner) || e.Key is not (Key.Space or Key.Enter))
            return;

        // Observe feedback only; the owner retains its keyboard activation semantics.
        // AbstractClickableNode starts centerOffset at zero in the clickable layout, which
        // is the Surface container, not its outer minimum-interactive allocation. Mapped
        // sources (navigation items) instead originate in the owner before their mapping.
        // Pointer input replaces this zero with the last observed clickable bounds' centre.
        var clickable = PressPositionMapper is null && Presenter is { } surface ? surface : _owner;
        var origin = _keyboardPressCenter ??
            clickable.TranslatePoint(clickable.ReflectLayoutMirror(default), _owner) ?? default;
        if (_source is not null)
        {
            if (IsEnabled && !_nativeKeyPresses.ContainsKey(e.Key))
            {
                var press = new MaterialInteractionEvent.Press(origin);
                _nativeKeyPresses.Add(e.Key, press);
                _source.Emit(press);
            }
        }
        else StartPress(origin);
    }

    private void OnKeyUp(object? sender, KeyEventArgs e)
    {
        if (ObservedInput.HasFlag(InteractionState.Pressed) && _owner is Button
            && ReferenceEquals(e.Source, _owner) && e.Key is (Key.Space or Key.Enter))
        {
            if (_source is not null)
            {
                if (_nativeKeyPresses.Remove(e.Key, out var press)) _source.Emit(new MaterialInteractionEvent.Release(press));
            }
            else EndPress();
        }
    }

    private void OnGotFocus(object? sender, FocusChangedEventArgs e)
    {
        if (!ObservedInput.HasFlag(InteractionState.Focused)) return;
        if (e.Handled && (_presenter?.ObserveHandledFocus != true || !ReferenceEquals(e.Source, _owner)))
            return;

        // Focusable.kt emits FocusInteraction for actual focus, including pointer and
        // programmatic focus. Core's desktop indication filters the same event by input
        // mode; elevation does not. Preserve the decision until the matching unfocus.
        if (_owner.IsFocused && !_interaction.HasFlag(InteractionState.Focused))
        {
            var mode = MaterialInputMode.For(_owner);
            mode?.ObserveFocusNavigation(e.NavigationMethod, _pressedPointer);
            _indicationFocused = mode?.IsKeyboard ?? true;
        }
        Set(InteractionState.Focused, _owner.IsFocused);
    }

    private void OnDetachedFromLogicalTree(object? sender, LogicalTreeAttachmentEventArgs e) =>
        ClearInputInteractions();

    private void ClearInputInteractions(bool finishRipples = false, bool deferStateLayer = false)
    {
        _deferSourceStateLayer = deferStateLayer;
        try { CancelSourceInput(); }
        finally { _deferSourceStateLayer = false; }
        _pressedPointer = null;
        PendingHover = HoverCheck.None;
        _enabledUnderPointer = false;
        // A hoisted source owns externally emitted interactions. Disabling native input only
        // cancels the native starts above, not an external drag/focus/press in the same source.
        if (_source is not null)
        {
            if (deferStateLayer && Motion is { } sourceMotion && !sourceMotion.Lifetime.IsCancellationRequested)
                _ = sourceMotion.Launch(async ct =>
                {
                    if (!await sourceMotion.WaitForNextFrameAsync(ct)) return;
                    UpdateStateLayer();
                }, "Disabled source state layer exit");
            return;
        }
        var hadInputInteraction = _interaction != InteractionState.None;
        var hadRipples = _ripples.Count != 0;

        _interaction = InteractionState.None;
        _interactions.Clear();
        _indicationFocused = true;

        var endingIndications = _indicationNativeStarts.Values.Select(End).ToArray();
        _indicationNativeStarts.Clear();
        var indicationGeneration = _indicationGeneration;
        if (deferStateLayer && Motion is { } indicationMotion && !indicationMotion.Lifetime.IsCancellationRequested)
            _ = indicationMotion.Launch(async ct =>
            {
                if (!await indicationMotion.WaitForNextFrameAsync(ct)) return;
                if (indicationGeneration == _indicationGeneration)
                    foreach (var ending in endingIndications) PublishIndication(ending);
            }, "Disabled focus indication exit");
        else
            foreach (var ending in endingIndications) PublishIndication(ending);

        foreach (var ripple in _ripples.ToArray())
        {
            if (finishRipples) ripple.Finish();
            else ripple.Dispose();
        }
        if (!finishRipples) _ripples.Clear();

        if (hadInputInteraction)
        {
            // Clickable's enabled update disposes interactions during recomposition.
            // Its StateLayer exit starts after that event frame, unlike pointer exits,
            // whose interaction collector runs directly before the next animation frame.
            if (deferStateLayer && Motion is { } motion && !motion.Lifetime.IsCancellationRequested)
                _ = motion.Launch(async ct =>
                {
                    if (!await motion.WaitForNextFrameAsync(ct)) return;
                    UpdateStateLayer();
                }, "Disabled state layer exit");
            else UpdateStateLayer();
            if (!deferStateLayer) NotifyInteractionChanged();
        }
        else if (hadRipples)
        {
            // A released ripple can outlive Pressed; removing it still changes the visual.
            _presenter?.OnInteractionFrame();
        }
    }

    internal void NotifyInteractionChanged(bool deferShape = false, bool sourceEvent = false)
    {
        Changed?.Invoke();
        // Starting a ripple can notify before a source event has finished processing.
        _presenter?.UpdateElevation(_owner, this, updateInteraction: sourceEvent || _source is null);
        // Disabling cancels Clickable's press during composition. Its shape observer
        // invalidates the following composition, unlike cancellation by a pointer event.
        if (deferShape && Motion is { } motion && !motion.Lifetime.IsCancellationRequested)
        {
            _presenter?.DeferShapeInteraction();
            _ = motion.Launch(async ct =>
            {
                if (!await motion.WaitForNextFrameAsync(ct)) return;
                // Drain this frame's existing animation callbacks before registering the
                // invalidated composition, as Core's frame recomposer does after sendFrame.
                Dispatcher.UIThread.Post(() =>
                {
                    if (!ct.IsCancellationRequested) _presenter?.OnInteractionChanged();
                }, DispatcherPriority.Background);
            }, "Disabled shape interaction");
        }
        else _presenter?.OnInteractionChanged();
    }

    internal void UpdateStateLayerConfiguration()
    {
        UpdateStateLayer();
        _presenter?.OnInteractionFrame();
    }

    private double OpacityFor(InteractionState interaction) =>
        interaction == InteractionState.Focused && MaterialInteraction.GetFocusFeedback(_owner) == FocusFeedback.InsetRing
            ? 0 : _presenter?.StateLayerOpacity(interaction) ?? 0;

    private void UpdateStateLayer()
    {
        // AndroidX stores entry interactions in arrival order and shows lastOrNull(). A fixed
        // focus-over-hover priority is observably wrong when a pointer enters an already focused
        // control.
        var sourceInteraction = _sourceInteractions.LastOrDefault(e => !_previousIndicationStarts.Contains(e)
            && e.StartState != InteractionState.Pressed && (e.StartState != InteractionState.Focused || _indicationFocused));
        var topmost = _source is null
            ? _interactions.LastOrDefault(state => !_previousNativeIndicationStates.Contains(state)
                && state != InteractionState.Pressed && (state != InteractionState.Focused || _indicationFocused))
            : sourceInteraction?.StartState ?? InteractionState.None;

        // Ripple.StateLayer stores and animates alpha as Float, including token values.
        var targetOpacity = (float)OpacityFor(topmost);

        if (topmost == _shownInteraction
            && ReferenceEquals(sourceInteraction, _shownSourceInteraction)
            && (_stateLayerAlpha is null || _stateLayerAlpha.TargetValue == targetOpacity))
            return;

        // An idle controller should not allocate animation tracks merely because its owner was
        // themed. The first visible interaction creates the state-layer track on demand.
        if (targetOpacity == 0 && _stateLayerAlpha is null)
            return;

        var duration = topmost == InteractionState.None
            ? StateLayer.FadeOutDuration(_shownInteraction)
            : StateLayer.FadeInDuration(topmost);

        _shownInteraction = topmost;
        // Ripple.StateLayer keys its transition by the start object's identity. A second
        // drag restarts even an equal-alpha animation, affecting the next interruption.
        _shownSourceInteraction = sourceInteraction;
        if (Motion is not { } motion || motion.Lifetime.IsCancellationRequested)
            return;
        var surface = _presenter;
        if (_stateLayerAlpha is null)
        {
            _stateLayerAlpha = new Animatable<float>(new FloatConverter(), 0f, VisibilityThresholds.Float);
            _stateLayerSubscription = motion.SubscribeValue(_stateLayerAlpha, _ => surface?.OnInteractionFrame());
        }
        var alpha = _stateLayerAlpha;
        _ = motion.Launch(ct => alpha.AnimateToAsync(motion, targetOpacity,
            new TweenSpec<float>(duration, easing: ComposeEasings.Linear), cancellationToken: ct), "State layer");
    }

    private void UpdateInteractionStack(InteractionState flag, bool active)
    {
        _previousNativeIndicationStates.Remove(flag);
        _interactions.Remove(flag);
        if (active)
            _interactions.Add(flag);
    }

    private void DrawRipples(DrawingContext context, IBrush brush, Size size)
    {
        if (_pendingMeasure is not null) return;
        var mirrored = _presenter?.Visual.HasMirroredCoordinates() == true;
        foreach (var ripple in _ripples)
            ripple.Draw(context, brush, OpacityFor(InteractionState.Pressed), size, RippleFollowsPresenterCenter, mirrored);
    }

    // Switch's ThumbNode measures its current animated size before launching the pressed snap.
    // Avalonia can settle the subsequent layout before the first render. Preserve the upstream
    // first-draw geometry from that measurement without moving ripple playback into the layout.
    internal void InitializeRippleDrawGeometry(Size size)
    {
        foreach (var ripple in _ripples) ripple.InitializeDrawGeometry(size);
    }

    private static void DrawStateLayer(DrawingContext context, IBrush brush, Rect area, double opacity)
    {
        // Compose's RippleNode draws `color.copy(alpha = animatedAlpha)` before Skia compositing.
        // Quantize to the same nearest 8-bit alpha before entering Avalonia's opacity stack.
        using (context.PushOpacity(MaterialInteractionRendering.ComposeOpacity(opacity)))
            // The rounded clip already antialiases the edge. Filling an ordinary rectangle avoids
            // antialiasing that edge a second time and producing a faint corner ring.
            context.DrawRectangle(brush, null, area);
    }

    private IBrush WithComposeReplacedAlpha(IBrush source)
    {
        // Compose's `Color.copy(alpha = ...)` replaces the Color alpha. A disabled content colour
        // carries 38% opacity, but a state layer must still use that colour's RGB at the full state
        // alpha. Passing the source brush through PushOpacity would incorrectly multiply the two.
        if (source is not ISolidColorBrush solid)
            return source;

        var color = solid.Color;
        _alphaReplacedBrush.Color = Color.FromArgb(byte.MaxValue, color.R, color.G, color.B);
        return _alphaReplacedBrush;
    }

    /// <summary>Stops a surface from drawing controller state once its lease is disposed.</summary>
    private sealed class PresenterLease : IDisposable
    {
        private readonly MaterialInteractionController _controller;
        private readonly IInteractionPresenter _presenter;
        private bool _disposed;

        internal PresenterLease(MaterialInteractionController controller, IInteractionPresenter presenter)
        {
            _controller = controller;
            _presenter = presenter;
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            _controller.Detach(_presenter);
        }
    }
}
