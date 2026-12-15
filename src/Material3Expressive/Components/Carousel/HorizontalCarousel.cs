using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ComposeAnimation;
using ComposeAnimation.Runtime;
using Material3Expressive.Foundation.Input;
using SmoothScroll.Avalonia.Interaction;
using Material3Expressive.Foundation.Rendering;

namespace Material3Expressive.Components;

/// <summary>A controlled horizontal keyline carousel with multi-browse, uncontained and centered hero arrangements.</summary>
public partial class HorizontalCarousel : ItemsControl, IPagerNestedScroll
{
    bool IScrollGestureSource.IsWaitingForDrag(IPointer pointer) => _pointer == pointer && !_dragging;
    Orientation? IScrollGestureSource.GestureAxis => CanDrag ? Orientation.Horizontal : null;
    (float Fraction, float Size, float Stride) IPagerNestedScroll.Grid =>
        ((float)CurrentItemOffsetFraction, _panel!.PageSize, _panel.PageStride);
    float IPagerNestedScroll.DispatchPixels(float amount) => DispatchPixels(amount, RequirePanel(),
        (float)(TopLevel.GetTopLevel(this)?.RenderScaling ?? 1));
    Task IPagerNestedScroll.SnapAsync(CancellationToken token) => Fling(0, 0, token);

    public static readonly StyledProperty<PagerSaveState?> SavedStateProperty =
        AvaloniaProperty.Register<HorizontalCarousel, PagerSaveState?>(nameof(SavedState));
    /// <summary>Optional application-owned state. Restore the saved page when supplied and
    /// automatically keep the position up to date while this pager is active.</summary>
    public PagerSaveState? SavedState { get => GetValue(SavedStateProperty); set => SetValue(SavedStateProperty, value); }

    public static readonly StyledProperty<bool> IsPrefetchEnabledProperty =
        AvaloniaProperty.Register<HorizontalCarousel, bool>(nameof(IsPrefetchEnabled));
    /// <summary>Prepare one additional page in the direction of motion. Off by default,
    /// matching the desktop platform scheduler. Templates may be instantiated before display.</summary>
    public bool IsPrefetchEnabled { get => GetValue(IsPrefetchEnabledProperty); set => SetValue(IsPrefetchEnabledProperty, value); }
    public static readonly StyledProperty<CarouselVariant> VariantProperty = AvaloniaProperty.Register<HorizontalCarousel, CarouselVariant>(nameof(Variant));
    public static readonly StyledProperty<double> ItemWidthProperty = AvaloniaProperty.Register<HorizontalCarousel, double>(nameof(ItemWidth), double.NaN,
        validate: value => double.IsNaN(value) || double.IsFinite(value) && value > 0);
    public static readonly StyledProperty<double> ItemSpacingProperty = AvaloniaProperty.Register<HorizontalCarousel, double>(nameof(ItemSpacing), validate: NonNegative);
    public static readonly StyledProperty<double> MinSmallItemWidthProperty = AvaloniaProperty.Register<HorizontalCarousel, double>(nameof(MinSmallItemWidth), 40, validate: Positive);
    public static readonly StyledProperty<double> MaxSmallItemWidthProperty = AvaloniaProperty.Register<HorizontalCarousel, double>(nameof(MaxSmallItemWidth), 56, validate: Positive);
    public static readonly StyledProperty<Thickness> ContentPaddingProperty = AvaloniaProperty.Register<HorizontalCarousel, Thickness>(nameof(ContentPadding));
    public static readonly StyledProperty<double> ScrollOffsetProperty = AvaloniaProperty.Register<HorizontalCarousel, double>(nameof(ScrollOffset), validate: double.IsFinite);
    public static readonly StyledProperty<CarouselFlingMode> FlingModeProperty = AvaloniaProperty.Register<HorizontalCarousel, CarouselFlingMode>(nameof(FlingMode));
    public static readonly StyledProperty<IAnimationSpec<float>?> SnapAnimationSpecProperty = AvaloniaProperty.Register<HorizontalCarousel, IAnimationSpec<float>?>(nameof(SnapAnimationSpec));
    public static readonly StyledProperty<IDecayAnimationSpec<float>?> DecayAnimationSpecProperty = AvaloniaProperty.Register<HorizontalCarousel, IDecayAnimationSpec<float>?>(nameof(DecayAnimationSpec));
    public static readonly DirectProperty<HorizontalCarousel, double> MaximumScrollOffsetProperty = AvaloniaProperty.RegisterDirect<HorizontalCarousel, double>(nameof(MaximumScrollOffset), o => o.MaximumScrollOffset);
    public static readonly DirectProperty<HorizontalCarousel, int> CurrentItemProperty = AvaloniaProperty.RegisterDirect<HorizontalCarousel, int>(nameof(CurrentItem), o => o.CurrentItem);
    public static readonly DirectProperty<HorizontalCarousel, double> CurrentItemOffsetFractionProperty = AvaloniaProperty.RegisterDirect<HorizontalCarousel, double>(nameof(CurrentItemOffsetFraction), o => o.CurrentItemOffsetFraction);
    public static readonly DirectProperty<HorizontalCarousel, bool> IsScrollInProgressProperty = AvaloniaProperty.RegisterDirect<HorizontalCarousel, bool>(nameof(IsScrollInProgress), o => o.IsScrollInProgress);
    private static bool NonNegative(double value) => double.IsFinite(value) && value >= 0;
    private static bool Positive(double value) => double.IsFinite(value) && value > 0;

    public CarouselVariant Variant { get => GetValue(VariantProperty); set => SetValue(VariantProperty, value); }
    /// <summary>Preferred large item width for MultiBrowse and CenteredHero, item width for Uncontained.
    /// NaN targets the available width. The final large item width can differ from the preference.</summary>
    public double ItemWidth { get => GetValue(ItemWidthProperty); set => SetValue(ItemWidthProperty, value); }
    public double ItemSpacing { get => GetValue(ItemSpacingProperty); set => SetValue(ItemSpacingProperty, value); }
    public double MinSmallItemWidth { get => GetValue(MinSmallItemWidthProperty); set => SetValue(MinSmallItemWidthProperty, value); }
    public double MaxSmallItemWidth { get => GetValue(MaxSmallItemWidthProperty); set => SetValue(MaxSmallItemWidthProperty, value); }
    /// <summary>Logical start/top/end/bottom padding. Main-axis padding is applied after masking.</summary>
    public Thickness ContentPadding { get => GetValue(ContentPaddingProperty); set => SetValue(ContentPaddingProperty, value); }
    /// <summary>Requested logical scroll distance in DIP. Layout clamps to the current content extent.</summary>
    public double ScrollOffset { get => GetValue(ScrollOffsetProperty); set => SetValue(ScrollOffsetProperty, value); }
    public CarouselFlingMode FlingMode { get => GetValue(FlingModeProperty); set => SetValue(FlingModeProperty, value); }
    /// <summary>Optional fling snap spec; values and velocities use physical pixels as in Compose.</summary>
    public IAnimationSpec<float>? SnapAnimationSpec { get => GetValue(SnapAnimationSpecProperty); set => SetValue(SnapAnimationSpecProperty, value); }
    public IDecayAnimationSpec<float>? DecayAnimationSpec { get => GetValue(DecayAnimationSpecProperty); set => SetValue(DecayAnimationSpecProperty, value); }
    public double MaximumScrollOffset => _maximum;
    public int CurrentItem => _current;
    public double CurrentItemOffsetFraction => _fraction;
    public bool IsScrollInProgress => _scrolling;
    private double _maximum, _fraction;
    private int _current;
    private bool _scrolling;
    private CarouselPanel? _panel;
    private TaskCompletionSource? _firstLayout;
    private AnimationChildScope? _animationScope;
    private CancellationTokenSource? _scrollCancellation;
    private readonly CarouselScrollPosition _scrollPosition = new();
    private (CarouselPosition Position, bool FromSavedState)? _pendingPosition;

    /// <summary>Captures the current logical item and its offset fraction, independently of viewport size.</summary>
    public CarouselPosition CapturePosition() => _pendingPosition?.Position ?? new(CurrentItem, (float)CurrentItemOffsetFraction);

    /// <summary>Restores a logical position at the next valid layout. May be called before mounting or
    /// before items arrive. A nonempty collection clamps the index to its current size.</summary>
    public void RestorePosition(CarouselPosition position) => QueuePosition(position, fromSavedState: false);

    private void QueuePosition(CarouselPosition position, bool fromSavedState)
    {
        VerifyAccess();
        CancelPointer(false);
        CancelScroll();
        _pendingPosition = (position, fromSavedState);
        _panel?.InvalidateMeasure();
    }

    internal bool TryTakeRestoredPosition(out CarouselPosition position)
    {
        if (_pendingPosition is not { } pending) { position = default; return false; }
        position = pending.Position; _pendingPosition = null; return true;
    }

    // Let the staged template resolve resources without attaching a visual,
    // creating a focus target, or adding an extra page to the layout.
    internal void AttachForPrefetch(Control child) => LogicalChildren.Add(child);
    internal void DetachPrefetch(Control child) => LogicalChildren.Remove(child);

    protected override Control CreateContainerForItemOverride(object? item, int index, object? recycleKey) => new CarouselItem();
    protected override bool NeedsContainerOverride(object? item, int index, out object? recycleKey) => NeedsContainer<CarouselItem>(item, out recycleKey);
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        _scrollInput.Cancel();
        CancelPointer(false);
        CancelScroll();
        _panel = null;
        base.OnApplyTemplate(e);
    }
    internal void SetPanel(CarouselPanel panel) => _panel = panel;
    internal void RebaseAfterMeasure(double offset, float density)
    {
        if (_scrollCancellation is not null) _scrollPosition.Rebase(offset, density);
        else SetCurrentValue(ScrollOffsetProperty, offset);
    }
    internal void Publish(double maximum, int current, double fraction)
    {
        if (_pendingPosition is null && (uint)current < (uint)ItemCount && _panel?.Strategy?.IsValid == true)
            SavedState?.Save(current, (float)fraction, ItemCount);
        SetAndRaise(MaximumScrollOffsetProperty, ref _maximum, maximum);
        SetAndRaise(CurrentItemProperty, ref _current, current);
        SetAndRaise(CurrentItemOffsetFractionProperty, ref _fraction, fraction);
    }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ScrollOffsetProperty) { _pendingPosition = null; _panel?.InvalidateArrange(); }
        else if (change.Property == SavedStateProperty)
        {
            if (_pendingPosition is { FromSavedState: true }) _pendingPosition = null;
            if (SavedState is { PageCount: > 0 } saved)
                QueuePosition(new(saved.Page, saved.OffsetFraction), fromSavedState: true);
            else _panel?.InvalidateArrange();
        }
        else if (change.Property == IsPrefetchEnabledProperty)
        {
            _panel?.ResetPrefetch();
            _panel?.InvalidateArrange();
        }
        else if (change.Property == VariantProperty || change.Property == ItemWidthProperty || change.Property == ItemSpacingProperty ||
            change.Property == MinSmallItemWidthProperty || change.Property == MaxSmallItemWidthProperty ||
            change.Property == ContentPaddingProperty || change.Property == FlowDirectionProperty)
            _panel?.InvalidateMeasure();
        if (change.Property == IsEffectivelyEnabledProperty || change.Property == UserScrollEnabledProperty || change.Property == FlowDirectionProperty)
        {
            _scrollInput.Cancel();
            CancelPointer(true, afterConfigurationCommit: true);
        }
    }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _focusedChild = null;
        CancelPointer(false);
        CancelScroll();
        base.OnDetachedFromVisualTree(e);
    }

    /// <summary>Immediately brings an item to its focal position. Indices are clamped to the current collection.</summary>
    public void ScrollToItem(int index)
    {
        VerifyAccess();
        CancelPointer(false);
        CancelScroll();
        _pendingPosition = null;
        var panel = RequirePanel();
        SetCurrentValue(ScrollOffsetProperty, panel.OffsetForItem(index));
    }

    /// <summary>Waits for the pager to be placed and jumps to the item's focal position at default
    /// mutation priority. May be called before the carousel is added to a window.</summary>
    public async Task ScrollToItemAsync(int index, CancellationToken cancellationToken = default)
    {
        await AwaitLayoutAsync(cancellationToken);
        if (_dragging || _scrollInput.IsReceiving) throw new OperationCanceledException();
        if (ItemCount == 0) return;
        ScrollToItem(index);
        // PagerState.snapToItem(forceRemeasure = true) publishes the new logical page before returning.
        UpdateLayout();
    }

    private async Task AwaitLayoutAsync(CancellationToken token)
    {
        VerifyAccess();
        token.ThrowIfCancellationRequested();
        while (!HasPlacedPager())
        {
            if (_firstLayout is null)
            {
                _firstLayout = new();
                LayoutUpdated += AfterLayout;
            }
            await _firstLayout.Task.WaitAsync(token);
            token.ThrowIfCancellationRequested();
        }
    }

    private bool HasPlacedPager() => _panel is { HasCompletedLayout: true, Strategy: { } strategy } &&
        (strategy.IsValid || ItemCount == 0) && _panel.IsAttachedToVisualTree();

    private void AfterLayout(object? sender, EventArgs e)
    {
        if (!HasPlacedPager()) return;
        LayoutUpdated -= AfterLayout;
        var ready = _firstLayout;
        _firstLayout = null;
        // Resume on the UI dispatcher after the placement pass. Starting an item jump
        // inside Arrange would reenter layout; a thread-pool continuation can miss this frame.
        Dispatcher.UIThread.Post(() => ready?.TrySetResult(), DispatcherPriority.Loaded);
    }

    /// <summary>Dispatches a logical delta in DIP directly to the measured pager and returns the
    /// consumed distance. This does not acquire scroll ownership or interrupt a gesture or animation.</summary>
    public double DispatchRawDelta(double delta)
    {
        VerifyAccess();
        var panel = RequirePanel();
        var density = (float)(TopLevel.GetTopLevel(this)?.RenderScaling ?? 1);
        var pixels = (float)delta * density;
        if (!float.IsFinite(pixels)) throw new ArgumentOutOfRangeException(nameof(delta));
        return DispatchPixels(pixels, panel, density) / density;
    }

    private float DispatchPixels(float pixels, CarouselPanel panel, float density)
    {
        if (_scrollCancellation is null)
            _scrollPosition.Rebase(Math.Clamp(ScrollOffset, 0, MaximumScrollOffset), density);

        var consumed = _scrollPosition.Consume(pixels, (float)MaximumScrollOffset * density, panel);
        if (_scrollCancellation is null)
            SetCurrentValue(ScrollOffsetProperty, _scrollPosition.Value);
        panel.PublishPosition(_scrollPosition.Position);
        return consumed;
    }

    /// <summary>Scrolls by a logical distance in DIP at default mutation priority and returns the consumed distance.</summary>
    public Task<double> ScrollByAsync(double distance, CancellationToken cancellationToken = default)
        => ScrollBy(distance, null, cancellationToken);

    /// <summary>Animates a logical distance in DIP and returns the total consumption, including boundary clamping.</summary>
    public Task<double> AnimateScrollByAsync(double distance, IAnimationSpec<float>? animationSpec = null, CancellationToken cancellationToken = default)
        => ScrollBy(distance, animationSpec ?? new SpringSpec<float>(), cancellationToken);

    /// <summary>Interrupts an active scroll of equal or lower priority. A cancelled touch drag
    /// runs the configured fling policy with zero release velocity.</summary>
    public async Task StopScrollAsync(MutatePriority priority = MutatePriority.Default, CancellationToken cancellationToken = default)
    {
        VerifyAccess();
        cancellationToken.ThrowIfCancellationRequested();
        if (!Enum.IsDefined(priority)) throw new ArgumentOutOfRangeException(nameof(priority));
        await AwaitLayoutAsync(cancellationToken);
        if ((_dragging || _scrollInput.IsReceiving) && priority < MutatePriority.UserInput)
            throw new OperationCanceledException();
        var inputCompletion = _scrollInput.Cancel();
        // DragGestureNode.processDragCancel delivers onDragStopped(Velocity.Zero), which can
        // start a distinct snap after the requested drag mutation has been stopped.
        if (_dragging) CancelPointer(settle: true);
        else CancelScroll();
        if (inputCompletion is not null) await inputCompletion;
    }

    private async Task<double> ScrollBy(double distance, IAnimationSpec<float>? animationSpec, CancellationToken cancellationToken)
    {
        VerifyAccess();
        if (!double.IsFinite(distance)) throw new ArgumentOutOfRangeException(nameof(distance));
        await AwaitLayoutAsync(cancellationToken);
        if (ItemCount == 0) return 0;
        var panel = RequirePanel();
        var density = (float)(TopLevel.GetTopLevel(this)?.RenderScaling ?? 1);
        var displacement = (float)distance * density;
        if (!float.IsFinite(displacement)) throw new ArgumentOutOfRangeException(nameof(distance));
        if (_dragging || _scrollInput.IsReceiving) throw new OperationCanceledException();
        CancelScroll();
        _pendingPosition = null;
        return await RunScrollDistance(panel, density, displacement, animationSpec, cancellationToken, reportCancellation: true);
    }

    /// <summary>Animates to the item's focal position using Compose's default float spring unless a spec is supplied.</summary>
    public async Task AnimateScrollToItemAsync(int index, IAnimationSpec<float>? animationSpec = null, CancellationToken cancellationToken = default)
    {
        VerifyAccess();
        cancellationToken.ThrowIfCancellationRequested();
        var position = CapturePosition();
        if (ItemCount == 0 || (index == position.Item && position.OffsetFraction == 0)) return;
        await AwaitLayoutAsync(cancellationToken);
        if (_dragging || _scrollInput.IsReceiving) throw new OperationCanceledException();
        if (ItemCount != 0) await AnimateScroll(index, animationSpec, cancellationToken, usePagerDistance: false);
    }

    private Task AnimateScroll(int index, IAnimationSpec<float>? animationSpec, CancellationToken cancellationToken, bool usePagerDistance)
    {
        VerifyAccess();
        cancellationToken.ThrowIfCancellationRequested();
        var panel = RequirePanel();
        CancelPointer(false);
        CancelScroll();
        _pendingPosition = null;
        index = Math.Clamp(index, 0, Math.Max(0, ItemCount - 1));
        if (panel.PreJumpPosition(index, ScrollOffset) is { } preJump)
        {
            SetCurrentValue(ScrollOffsetProperty, panel.OffsetForItem(preJump));
            panel.InvalidateArrange();
        }
        var density = (float)(TopLevel.GetTopLevel(this)?.RenderScaling ?? 1);
        var initial = (float)Math.Clamp(ScrollOffset, 0, MaximumScrollOffset) * density;
        var displacement = panel.ScrollDistanceToItem(index, initial, usePagerDistance);
        if (displacement == 0) return Task.CompletedTask;
        return RunScrollDistance(panel, density, displacement, animationSpec ?? new SpringSpec<float>(), cancellationToken, reportCancellation: false);
    }

    private Task<double> RunScrollDistance(CarouselPanel panel, float density, float displacement, IAnimationSpec<float>? animationSpec,
        CancellationToken cancellationToken, bool reportCancellation)
    {
        _scrollPosition.Rebase(Math.Clamp(ScrollOffset, 0, MaximumScrollOffset), density);
        var scope = _scrollInput.Motion.CreateChild("Carousel programmatic scroll");
        _animationScope = scope;
        var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _scrollCancellation = cancellation;
        return Run();

        async Task<double> Run()
        {
            try
            {
                using var binding = scope.BindAnimatedValue(this, ScrollOffsetProperty, _scrollPosition);
                SetAndRaise(IsScrollInProgressProperty, ref _scrolling, true);
                var previous = 0f;
                void ConsumeTo(float value)
                {
                    previous += _scrollPosition.Consume(value - previous, (float)MaximumScrollOffset * density, panel);
                    panel.PublishPosition(_scrollPosition.Position);
                }
                if (!cancellation.IsCancellationRequested)
                {
                    if (animationSpec is null) ConsumeTo(displacement);
                    else await SuspendAnimation.AnimateAsync(scope, new FloatConverter(), 0, displacement,
                        animationSpec: animationSpec, block: (value, _) => ConsumeTo(value), cancellationToken: cancellation.Token);
                }
                if (reportCancellation) cancellation.Token.ThrowIfCancellationRequested();
                return previous / density;
            }
            finally
            {
                if (ReferenceEquals(_scrollCancellation, cancellation))
                {
                    SetCurrentValue(ScrollOffsetProperty, _scrollPosition.Value);
                    _scrollCancellation = null;
                    _animationScope = null;
                    SetAndRaise(IsScrollInProgressProperty, ref _scrolling, false);
                }
                cancellation.Dispose();
                scope.Dispose();
            }
        }
    }

    private CarouselPanel RequirePanel() => _panel is { Strategy.IsValid: true } panel ? panel
        : throw new InvalidOperationException("Lay out the carousel at a finite width before scrolling to an item.");
    internal float FlingGestureDelta { get; private set; }

    private void CancelScroll()
    {
        FlingGestureDelta = 0;
        _bringRequests.Clear();
        _bringingIntoView = false;
        _trackingFocusedChild = false;
        _pendingSettle?.Dispose();
        _pendingSettle = null;
        var offset = ScrollOffset;
        var cancellation = _scrollCancellation;
        _scrollCancellation = null;
        cancellation?.Cancel();
        _animationScope?.Dispose();
        _animationScope = null;
        if (cancellation is not null) SetCurrentValue(ScrollOffsetProperty, offset);
        SetAndRaise(IsScrollInProgressProperty, ref _scrolling, false);
    }

    /// <summary>Runs the configured fling with a logical velocity in DIP/s and returns unconsumed velocity.</summary>
    public Task<double> FlingAsync(double velocity, CancellationToken cancellationToken = default)
    {
        VerifyAccess();
        CancelPointer(false);
        return Fling(velocity, 0, cancellationToken);
    }

    private Task<double> Fling(double velocity, float gestureDelta, CancellationToken cancellationToken, bool dispatchRelease = false)
    {
        VerifyAccess();
        ArgumentOutOfRangeException.ThrowIfNotEqual(double.IsFinite(velocity), true, nameof(velocity));
        cancellationToken.ThrowIfCancellationRequested();
        var panel = RequirePanel();
        CancelScroll();
        _pendingPosition = null;
        var density = (float)(TopLevel.GetTopLevel(this)?.RenderScaling ?? 1);
        _scrollPosition.Rebase(Math.Clamp(ScrollOffset, 0, MaximumScrollOffset), density);
        var mode = FlingMode == CarouselFlingMode.Default
            ? Variant == CarouselVariant.Uncontained ? CarouselFlingMode.NoSnap : CarouselFlingMode.SingleAdvance : FlingMode;
        var decay = DecayAnimationSpec ?? ComposeAnimation.Runtime.DecayAnimationSpec.SplineBasedDecay<float>(density);
        var snap = SnapAnimationSpec ?? new SpringSpec<float>(stiffness: 400);
        var scope = _scrollInput.Motion.CreateChild("Carousel fling");
        _animationScope = scope;
        var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _scrollCancellation = cancellation;
        FlingGestureDelta = gestureDelta;
        SetAndRaise(IsScrollInProgressProperty, ref _scrolling, true);
        return Run();

        async Task<double> Run()
        {
            try
            {
                using var binding = scope.BindAnimatedValue(this, ScrollOffsetProperty, _scrollPosition);
                var pixelsPerSecond = (float)velocity * density;
                var remaining = dispatchRelease
                    ? await _scrollInput.ReleaseAsync(pixelsPerSecond, Animate, cancellation.Token)
                    : await Animate(pixelsPerSecond, cancellation.Token);
                return remaining / density;

                float Consume(float delta) => _scrollPosition.Consume(delta, (float)MaximumScrollOffset * density, panel);
                Task<float> Animate(float speedPx, CancellationToken ct) => SnapFling.RunAsync(scope, speedPx, decay, snap,
                    delta => _scrollInput.Move(delta, Consume, isUserInput: false),
                    (speed, decayOffset) => mode == CarouselFlingMode.NoSnap ? decayOffset
                        : panel.ApproachOffset(_scrollPosition.Position, speed, decayOffset, mode),
                    speed => mode == CarouselFlingMode.NoSnap ? 0
                        : panel.SnapOffset(_scrollPosition.Position, speed, gestureDelta, density, FlowDirection), ct);
            }
            finally
            {
                if (ReferenceEquals(_scrollCancellation, cancellation))
                {
                    SetCurrentValue(ScrollOffsetProperty, _scrollPosition.Value);
                    _scrollCancellation = null; _animationScope = null;
                    FlingGestureDelta = 0;
                    SetAndRaise(IsScrollInProgressProperty, ref _scrolling, false);
                }
                cancellation.Dispose(); scope.Dispose();
            }
        }
    }
}

/// <summary>A carousel's logical position. Persist this value with the page's application state;
/// the receiving carousel supplies the current collection and layout.</summary>
public readonly record struct CarouselPosition
{
    [System.Text.Json.Serialization.JsonConstructor]
    public CarouselPosition(int item, float offsetFraction = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(item);
        if (!float.IsFinite(offsetFraction) || offsetFraction is < -.5f or > .5f)
            throw new ArgumentOutOfRangeException(nameof(offsetFraction), "The item offset fraction must be between -0.5 and 0.5.");
        Item = item; OffsetFraction = offsetFraction;
    }
    public int Item { get; }
    public float OffsetFraction { get; }
}

/// <summary>Current keyline mask, in DIP. The item's content retains its full layout size.</summary>
public readonly record struct CarouselItemDrawInfo(double Size, double MinSize, double MaxSize, Rect MaskRect);

/// <summary>A carousel item with an optional shape mask and border.</summary>
public class CarouselItem : ContentControl
{
    public static readonly StyledProperty<MaterialShape?> ShapeProperty = MaterialSurface.ShapeProperty.AddOwner<CarouselItem>();
    /// <summary>Optional logical shape. Null uses CornerRadius. The mounted mask remembers its initial shape.</summary>
    public MaterialShape? Shape { get => GetValue(ShapeProperty); set => SetValue(ShapeProperty, value); }
    public static readonly DirectProperty<CarouselItem, CarouselItemDrawInfo> DrawInfoProperty =
        AvaloniaProperty.RegisterDirect<CarouselItem, CarouselItemDrawInfo>(nameof(DrawInfo), o => o.DrawInfo);
    private CarouselItemDrawInfo _drawInfo;
    public CarouselItemDrawInfo DrawInfo => _drawInfo;
    private CarouselMask? _mask, _clip;
    private SurfaceOutline? _outline;
    private readonly CarouselMaskShape _borderShape, _maskShape;
    private double _shapeDensity;
    public CarouselItem()
    {
        _borderShape = new(UpdateMask);
        _maskShape = new(UpdateMask);
    }
    internal void UpdateDrawInfo(CarouselItemDrawInfo info)
    {
        SetAndRaise(DrawInfoProperty, ref _drawInfo, info);
        UpdateMask();
    }
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _mask = e.NameScope.Find<CarouselMask>("PART_Mask");
        _clip = e.NameScope.Find<CarouselMask>("PART_Clip");
        _outline = e.NameScope.Find<SurfaceOutline>("PART_Outline");
        _borderShape.Reset();
        _maskShape.Reset();
        UpdateMask();
    }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == CornerRadiusProperty || change.Property == ShapeProperty || change.Property == FlowDirectionProperty ||
            change.Property == BorderBrushProperty || change.Property == BorderThicknessProperty)
            UpdateMask();
    }
    private void UpdateMask()
    {
        if (_mask is null || _outline is null || !this.IsAttachedToVisualTree()) return;
        // carouselItem's outer graphics layer clips both user content and maskBorder
        // to the rectangular keyline bounds. maskClip is the separate rounded inner shape.
        if (_clip is not null) _clip.Clip = DrawInfo.MaskRect == new Rect(Bounds.Size) ? null : new RectangleGeometry(DrawInfo.MaskRect);
        var rect = DrawInfo.MaskRect.Intersect(new Rect(Bounds.Size));
        if (rect.Width < 0 || rect.Height < 0) return;
        var density = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        if (_shapeDensity != density) { _shapeDensity = density; _maskShape.Reset(); _borderShape.Reset(); }
        // CarouselItemScope.rememberMaskShape keys on draw-info identity and density, not shape.
        _maskShape.Configure(Shape, CornerRadius, remember: true);
        _mask.Clip = _maskShape.Geometry(rect, FlowDirection, density);
        if (BorderBrush is null || BorderThickness == default) _borderShape.Reset();
        else _borderShape.Configure(Shape, CornerRadius, remember: true);
        if (_borderShape.HasShape && !BorderThickness.IsUniform)
            throw new InvalidOperationException("MaterialShape borders require uniform BorderThickness.");
        // Shape paths retain the translated mask origin. BorderLogic uses the outline's
        // bounds to clamp the stroke and size its cache independently of the layout.
        _outline.Width = _borderShape.HasShape ? Bounds.Width : rect.Width;
        _outline.Height = _borderShape.HasShape ? Bounds.Height : rect.Height;
        _outline.PathBounds = rect;
        _outline.RenderTransform = _borderShape.HasShape ? null : new TranslateTransform(rect.X, rect.Y);
        _outline.ShapePath = _borderShape.HasShape ? _borderShape.Geometry(rect, FlowDirection, density) : null;
        _outline.CornerRadius = _borderShape.Corners;
    }
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        UpdateMask();
    }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _maskShape.Reset(); _borderShape.Reset();
        base.OnDetachedFromVisualTree(e);
    }
}
