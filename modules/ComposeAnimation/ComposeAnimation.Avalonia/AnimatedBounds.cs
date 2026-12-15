using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Metadata;
using Avalonia.VisualTree;
using ComposeAnimation.Runtime;

namespace ComposeAnimation;

/// <summary>
/// Animates complete rectangles and remeasures live content inside an explicit <see cref="LookaheadRoot"/>.
/// Use <see cref="MotionSlot"/> for transitions between ordinary Avalonia layout slots.
/// </summary>
/// <remarks>
/// The outer and inner rectangles surround TargetSize, Padding and IntermediateLayout in that order.
/// The child receives fixed constraints during a resize. Use a <see cref="LookaheadBoundary"/>
/// to host native content. TargetSize includes padding. Width and Height apply to each pass
/// within the incoming constraints.
///
/// The default parent layout mode reserves the destination. CurrentBounds reports the live
/// presentation. Hiding the control or leaving its root resets motion. A temporary detach can
/// resume in the same root with a compatible coordinate system. Use <see cref="Lookahead.MoveContent"/>
/// to preserve motion across a synchronous parent change involving scrolling ancestors.
/// </remarks>
public sealed class AnimatedBounds : Control, ILookaheadLayoutNode, ILookaheadPlacementHost,
    ILookaheadPlacementApproach, ILookaheadMotionFrameObserver, ILookaheadMoveParticipant, IAnimationScopeHost
{
    public static readonly StyledProperty<Control?> ChildProperty = Decorator.ChildProperty.AddOwner<AnimatedBounds>();
    public static readonly StyledProperty<Thickness> PaddingProperty = Decorator.PaddingProperty.AddOwner<AnimatedBounds>();
    [Content]
    public Control? Child { get => GetValue(ChildProperty); set => SetValue(ChildProperty, value); }
    public Thickness Padding { get => GetValue(PaddingProperty); set => SetValue(PaddingProperty, value); }

    public static readonly DirectProperty<AnimatedBounds, Rect?> CurrentBoundsProperty =
        AvaloniaProperty.RegisterDirect<AnimatedBounds, Rect?>(nameof(CurrentBounds), value => value.CurrentBounds);
    public static readonly DirectProperty<AnimatedBounds, Rect?> TargetBoundsProperty =
        AvaloniaProperty.RegisterDirect<AnimatedBounds, Rect?>(nameof(TargetBounds), value => value.TargetBounds);
    public static readonly DirectProperty<AnimatedBounds, bool> IsRunningProperty =
        AvaloniaProperty.RegisterDirect<AnimatedBounds, bool>(nameof(IsRunning), value => value.IsRunning);
    private Rect? _currentBounds;
    private Rect? _targetBounds;
    private bool _isRunning;
    public Rect? CurrentBounds => _currentBounds;
    public Rect? TargetBounds => LookaheadCoordinates.TryGetTargetBounds(this, out var bounds,
        ReferenceElement, includeMotionFrameOfReference: true) ? bounds : null;

    public static readonly StyledProperty<BoundsTransform> BoundsTransformProperty =
        AvaloniaProperty.Register<AnimatedBounds, BoundsTransform>(nameof(BoundsTransform),
            new BoundsTransform(), validate: value => value is not null);
    public static readonly StyledProperty<Size?> TargetSizeProperty =
        AvaloniaProperty.Register<AnimatedBounds, Size?>(nameof(TargetSize), validate: size => size is null ||
            double.IsFinite(size.Value.Width) && double.IsFinite(size.Value.Height) &&
            size.Value.Width >= 0 && size.Value.Height >= 0);
    public static readonly StyledProperty<BoundsLayout> IntermediateLayoutProperty =
        AvaloniaProperty.Register<AnimatedBounds, BoundsLayout>(nameof(IntermediateLayout),
            BoundsLayout.Empty, validate: value => value is not null);
    public static readonly StyledProperty<Control?> ReferenceElementProperty =
        AvaloniaProperty.Register<AnimatedBounds, Control?>(nameof(ReferenceElement));
    public static readonly StyledProperty<BoundsParentLayoutMode> ParentLayoutModeProperty =
        AvaloniaProperty.Register<AnimatedBounds, BoundsParentLayoutMode>(nameof(ParentLayoutMode),
            BoundsParentLayoutMode.TargetSize, validate: value => Enum.IsDefined(value));
    public static readonly StyledProperty<bool> AnimateMotionFrameOfReferenceProperty =
        AvaloniaProperty.Register<AnimatedBounds, bool>(nameof(AnimateMotionFrameOfReference));

    /// <summary>Coordinate ancestor, defaulting to the domain reference. Changing it resets both animations.</summary>
    public Control? ReferenceElement { get => GetValue(ReferenceElementProperty); set => SetValue(ReferenceElementProperty, value); }
    // Earlier XAML bound this name. Both spellings must use the same property store.
    /// <summary>Compatibility alias for <see cref="ReferenceElementProperty"/>.</summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public static readonly StyledProperty<Control?> ReferenceScopeProperty = ReferenceElementProperty;
    /// <summary>Compatibility alias for <see cref="ReferenceElement"/>.</summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public Control? ReferenceScope { get => ReferenceElement; set => ReferenceElement = value; }

    /// <summary>TargetSize reserves destination space. AnimatedSize requires a participating parent.</summary>
    public BoundsParentLayoutMode ParentLayoutMode { get => GetValue(ParentLayoutModeProperty); set => SetValue(ParentLayoutModeProperty, value); }
    /// <summary>Include continuous motion (such as scroll) in animation targets. Changing this resets motion.</summary>
    public bool AnimateMotionFrameOfReference
    {
        get => GetValue(AnimateMotionFrameOfReferenceProperty);
        set => SetValue(AnimateMotionFrameOfReferenceProperty, value);
    }

    public BoundsTransform BoundsTransform
    {
        get => GetValue(BoundsTransformProperty);
        set => SetValue(BoundsTransformProperty, value);
    }
    public Size? TargetSize { get => GetValue(TargetSizeProperty); set => SetValue(TargetSizeProperty, value); }
    public BoundsLayout IntermediateLayout
    {
        get => GetValue(IntermediateLayoutProperty);
        set => SetValue(IntermediateLayoutProperty, value);
    }
    public bool IsRunning => _isRunning;

    private readonly BoundsAnimationState _outer;
    private readonly BoundsAnimationState _inner;
    private readonly LookaheadPresentationHost _presentation;
    private LayoutConstraints _presentationConstraints;
    private bool _updatingPresentation;
    private LookaheadContext? _context;
    private Control? _reference;
    private ObservedFrameScope? _runScope;
    private readonly ScopeResumeBinding _scopeBinding;
    private bool _attached;
    // Motion-frame offset (owner to reference) minus the motion basis at the last approach
    // measure. A resume is exact only when this is unchanged: true after a committed move (the
    // basis absorbed the delta) and after a reparent with no motion-frame edge change (Q-H).
    private Vector _lastMotionFrame;
    private Rect _outerSample;
    private Rect _innerSample;
    private long _lifecycle;
    private TargetLayout? _targetLayout;
    private TargetLayout? _approachLayout;
    private LayoutConstraints? _lastInnerConstraints;
    private MoveState? _pendingMove;
    private Vector _motionBasis;
    private sealed record TargetLayout(BoundsLayoutResult Layout, LayoutConstraints InnerConstraints,
        Size InnerSize, Rect InnerBounds);

    static AnimatedBounds()
    {
        AffectsMeasure<AnimatedBounds>(TargetSizeProperty, IntermediateLayoutProperty,
            ChildProperty, PaddingProperty, ParentLayoutModeProperty);
    }

    // D17: a rebuild while attached keeps both boundaries (value, velocity, target), the target
    // layout, reference and motion basis, and re-runs them in the replacement scope. A reparent
    // outside a move transaction has no committed basis delta: resume only when the motion-frame
    // offset to the same reference is unchanged; otherwise release (snap) as before (Q-H).
    void IAnimationScopeHost.OnScopeChanged(AnimationScopeChangedEventArgs e)
    {
        // Intentional: the old run scope is dead in every branch.
        _runScope = null;
        _scopeBinding.Handle(e,
            onResume: motion =>
            {
                if (_outer.Value is null && _inner.Value is null) return false;
                // Q-E: the drain never runs while a MoveContent is open (the window root's move flag
                // holds it until commit/abort), so this always sees a committed basis; no host defers.
                if (!CanResumeBasis())
                {
                    Release(); // Q-H: a changed motion-frame basis cannot resume
                    return false;
                }
                _runScope = ObservedFrameScope.Faulting(motion);
                _outer.Resume(_runScope, BoundsTransform);
                _inner.Resume(_runScope, BoundsTransform);
                return true;
            },
            // Intentional: Bounds also unbinds its lookahead context on a final end.
            onLost: () => { Release(); BindContext(null); },
            // Intentional: Bounds owns arrange-time placement too.
            invalidate: _ =>
            {
                InvalidateMeasure();
                InvalidateArrange();
            });
    }

    private bool CanResumeBasis()
    {
        if (_context is not { } context || _reference is not { } reference) return false;
        if (LookaheadScope.FindContext(this) != context) return false;
        if ((ReferenceElement ?? context.Owner) != reference)
        {
            return false;
        }
        if (reference != this && !this.GetVisualAncestors().Contains(reference)) return false;
        return AnimateMotionFrameOfReference ||
            LookaheadCoordinates.MotionOffset(this, reference) - _motionBasis == _lastMotionFrame;
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _attached = true;
        if (_context is not null)
        {
            _context.TargetInvalidated += ClearPublishedTarget;
        }
        base.OnAttachedToVisualTree(e);
    }

    public AnimatedBounds()
    {
        _outer = new BoundsAnimationState(SampleChanged, error => AnimationScope.ReportError(this, error));
        _inner = new BoundsAnimationState(SampleChanged, error => AnimationScope.ReportError(this, error));
        _scopeBinding = new ScopeResumeBinding(this, () => _attached, () => { Release(); BindContext(null); },
            binding => { _outer.Preserve(binding); _inner.Preserve(binding); });
        _presentation = new LookaheadPresentationHost(this, MeasurePresentation, ArrangeApproach, ContentInvalidated);
        _presentation.UseLayoutRounding = false;
        VisualChildren.Add(_presentation);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (_outer is null) return;
        if (change.Property == IsVisibleProperty && !IsVisible) Release();
        if (change.Property == ChildProperty)
        {
            _presentation.SetChild(null);
            if (change.OldValue is Control oldChild)
            {
                ((ISetLogicalParent)oldChild).SetParent(null);
                LogicalChildren.Remove(oldChild);
                ConstrainedMeasure.Forget(oldChild);
            }
            if (change.NewValue is Control newChild)
            {
                ((ISetLogicalParent)newChild).SetParent(this);
                LogicalChildren.Add(newChild);
                _presentation.SetChild(newChild);
            }
            _presentation.InvalidateApproachMeasure();
        }
        if (change.Property == BoundsTransformProperty)
        {
            InvalidateMeasure();
        }
        else if (change.Property == ReferenceElementProperty || change.Property == AnimateMotionFrameOfReferenceProperty)
        {
            Release();
            InvalidateMeasure();
            _context?.InvalidateApproachPlacement();
        }
    }

    protected override Size MeasureOverride(Size availableSize)
        => MeasureApproach(LayoutConstraints.AtMost(availableSize).ApplyTo(this));

    private Size MeasureApproach(LayoutConstraints constraints)
    {
        _context?.VerifyLayoutAllowed();
        try
        {
            _presentationConstraints = constraints;
            _updatingPresentation = true;
            _presentation.InvalidateApproachMeasure();
            _presentation.Measure(constraints.MaxSize);
            return _presentation.DesiredSize;
        }
        catch
        {
            // Layout-policy/child failures are structural errors, not animation-spec errors.
            // Stop frame requests and invalidate Avalonia's optimistic Measure cache before rethrowing.
            Release();
            InvalidateMeasure();
            InvalidateArrange();
            throw;
        }
        finally { _updatingPresentation = false; }
    }

    private Size MeasurePresentation(Size available)
    {
        if (LookaheadScope.FindContext(this)?.TryPreparationMeasure(this, out var prepared) == true)
        {
            if (prepared.LayoutData is TargetLayout layout && Child is { } child)
            {
                ConstrainedMeasure.Measure(child, layout.InnerConstraints);
            }
            return prepared.MeasuredSize;
        }
        var result = MeasureApproachCore(_presentationConstraints);
        return ParentLayoutMode == BoundsParentLayoutMode.TargetSize && LookaheadRoot.TargetForCurrentPass(this) is { } target
            ? _presentationConstraints.Constrain(target.MeasuredSize) : result;
    }

    private void BindContext(LookaheadContext? context)
    {
        if (_context == context) return;
        if (_attached && _context is not null)
        {
            _context.TargetInvalidated -= ClearPublishedTarget;
        }
        _context = context;
        if (_attached && _context is not null)
        {
            _context.TargetInvalidated += ClearPublishedTarget;
        }
    }

    private void ClearPublishedTarget() => SetAndRaise(TargetBoundsProperty, ref _targetBounds, null);

    private void ContentInvalidated()
    {
        if (_updatingPresentation) return;
        // Target inputs are subscribed by the coordinator. A descendant approach changing
        // DesiredSize only requires presentation work, not a new target generation.
        if (ParentLayoutMode == BoundsParentLayoutMode.AnimatedSize || _context?.IsTargetDirty != false) InvalidateMeasure();
        InvalidateArrange();
    }

    private Size MeasureApproachCore(LayoutConstraints constraints)
    {
        _context?.VerifyLayoutAllowed();
        var root = LookaheadScope.FindParticipatingContext(this);
        var target = LookaheadRoot.TargetForCurrentPass(this);
        if (root is null || target is null || this.GetVisualParent() is not ILookaheadPlacementHost)
        {
            BindContext(null);
            throw new NotSupportedException(
                "AnimatedBounds requires an explicit LookaheadRoot and a participating placement parent. " +
                "Use MotionSlot for ordinary Avalonia layout.");
        }
        var layout = target.LayoutData as TargetLayout ??
            throw new InvalidOperationException("AnimatedBounds requires complete target layout data.");
        if (_context != root) Release();
        BindContext(root);
        _reference = LookaheadCoordinates.ResolveReference(this, root, ReferenceElement);
        _lastMotionFrame = LookaheadCoordinates.MotionOffset(this, _reference) - _motionBasis;
        _targetLayout = layout;
        EnsureScope();
        var runScope = _runScope?.Faulted == false ? _runScope : null;
        var lifecycle = _lifecycle;
        var outerTarget = ToReference(target.Bounds);
        var innerTarget = ToReference(layout.InnerBounds);
        _outer.UpdateTarget(outerTarget, runScope, BoundsTransform);
        if (lifecycle == _lifecycle) // A user BoundsTransform can reset or detach this owner.
            _inner.UpdateTarget(innerTarget, runScope, BoundsTransform);
        // Capture both boundaries once for this measure/arrange pass. No live Bounds reads.
        _outerSample = _outer.Value ?? outerTarget;
        _innerSample = _inner.Value ?? innerTarget;
        // The outer boundary admits the incoming constraints. The inner boundary replaces them
        // with its animated size, analogous to Compose's inner fixed-constraints node.
        _approachLayout = MeasureLayout(constraints, (child, _) =>
        {
            var size = NonNegativeSize(_innerSample);
            var requested = InnerConstraints(layout, size);
            ConstrainedMeasure.Measure(child, requested);
            _lastInnerConstraints = requested;
            // The virtual inner node reports its animated size to the intermediate policy.
            return size;
        });
        PublishGeometry();
        return constraints.Constrain(NonNegativeSize(_outerSample));
    }

    bool ILookaheadPlacementApproach.AppliesPositionApproach => ParentLayoutMode == BoundsParentLayoutMode.AnimatedSize;

    Point ILookaheadPlacementApproach.ApproachPosition(LookaheadContext root, Point target)
        => ReferenceEquals(root, _context) && ParentLayoutMode == BoundsParentLayoutMode.AnimatedSize
            ? ToRoot(_outerSample).TopLeft : target;

    void ILookaheadMotionFrameObserver.InvalidateMotionFrame()
    {
        if (AnimateMotionFrameOfReference) InvalidateMeasure();
    }

    private Rect ToReference(Rect bounds)
    {
        var reference = _reference!;
        var origin = reference == _context?.Owner ? default : _context!.Snapshot!.Results[reference].Bounds.TopLeft;
        var motion = AnimateMotionFrameOfReference ? LookaheadCoordinates.MotionOffset(this, reference) : default;
        return new Rect(bounds.TopLeft - new Vector(origin.X, origin.Y) + motion + _motionBasis, bounds.Size);
    }

    private Rect ToRoot(Rect bounds)
    {
        // Release can be called synchronously from a user animation policy during measurement.
        var reference = _reference ?? LookaheadCoordinates.ResolveReference(this, _context!, ReferenceElement);
        var origin = reference == _context?.Owner ? default : LookaheadPlacement.RootPosition(reference);
        var motion = AnimateMotionFrameOfReference ? default : LookaheadCoordinates.MotionOffset(this, reference);
        return new Rect(bounds.TopLeft + new Vector(origin.X, origin.Y) + motion - _motionBasis, bounds.Size);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        try
        {
            if (ParentLayoutMode == BoundsParentLayoutMode.TargetSize && _context is not null)
            {
                _updatingPresentation = true;
                try { _presentation.Measure(_presentationConstraints.MaxSize); }
                finally { _updatingPresentation = false; }
                var display = ToRoot(new Rect(_outerSample.TopLeft, NonNegativeSize(_outerSample)));
                var origin = LookaheadPlacement.RootPosition(this);
                LookaheadPlacement.ArrangeChild(this, _presentation,
                    new Rect(display.TopLeft - new Vector(origin.X, origin.Y), display.Size));
            }
            else LookaheadPlacement.ArrangeChild(this, _presentation, new Rect(finalSize));
            PublishGeometry();
            return finalSize;
        }
        catch
        {
            Release();
            InvalidateMeasure();
            InvalidateArrange();
            throw;
        }
    }

    private Size ArrangeApproach(Size finalSize)
    {
        _context?.VerifyLayoutAllowed();
        if (Child is { } child)
        {
            if (_context is not null && LookaheadRoot.TargetForCurrentPass(this) is not null)
            {
                var layout = _approachLayout ?? throw new InvalidOperationException("Actual placement requires a measured intermediate layout.");
                var origin = LookaheadPlacement.RootPosition(_presentation);
                var offset = layout.Layout.Place(new(layout.Layout.Size, layout.InnerSize, origin, false));
                if (!ReferenceEquals(layout, _approachLayout) || Child != child) return finalSize;
                var naturalPosition = origin + new Vector(offset.X, offset.Y);
                var animated = ToRoot(new Rect(_innerSample.TopLeft, NonNegativeSize(_innerSample)));
                // The virtual inner boundary compensates the intermediate placement, just as
                // the inner approach modifier offsets its placeable in Compose. Its final root
                // position stays on the bounds trajectory even when the middle layer moves.
                var compensation = animated.TopLeft - naturalPosition;
                LookaheadPlacement.ArrangeChild(_presentation, child,
                    new Rect(offset + compensation, animated.Size));
            }
        }
        return finalSize;
    }

    private TargetLayout MeasureLayout(LayoutConstraints incoming, Func<Control, LayoutConstraints, Size> measure)
    {
        var policy = BoundsLayout.Padding(EffectivePadding).Then(IntermediateLayout);
        if (TargetSize is { } size) policy = BoundsLayout.FixedSize(size).Then(policy);
        Size inner = default;
        LayoutConstraints innerConstraints = default;
        var result = policy.Evaluate(incoming, constraints =>
        {
            innerConstraints = constraints;
            return inner = Child is { } child ? measure(child, constraints) : constraints.Constrain(default(Size));
        });
        return new(result, innerConstraints, inner, default);
    }

    private LayoutConstraints InnerConstraints(TargetLayout layout, Size sample)
        => _inner.IsRunning ? LayoutConstraints.Fixed(sample) : layout.InnerConstraints;

    private Thickness EffectivePadding => UseLayoutRounding
        ? LayoutHelper.RoundLayoutThickness(Padding, LayoutHelper.GetLayoutScale(this)) : Padding;

    private static Size NonNegativeSize(Rect bounds) => new(Math.Max(0, bounds.Width), Math.Max(0, bounds.Height));

    private void SampleChanged()
    {
        if (_pendingMove is { } pending) pending.FrameAdvanced = true;
        var outer = _outer.Value;
        var inner = _inner.Value;
        if (ParentLayoutMode == BoundsParentLayoutMode.TargetSize)
        {
            if (outer is { } nextOuter && inner is { } nextInner)
            {
                if (nextOuter.Size != _outerSample.Size || nextInner.Size != _innerSample.Size ||
                    _targetLayout is { } localLayout && InnerConstraints(localLayout, NonNegativeSize(nextInner)) != _lastInnerConstraints)
                    _presentation.InvalidateApproachMeasure();
                _outerSample = nextOuter;
                _innerSample = nextInner;
            }
            InvalidateArrange();
            _context?.InvalidateApproachPlacement();
            PublishGeometry();
            return;
        }
        if (outer is { } outerBounds && inner is { } innerBounds &&
            outerBounds.Size == _outerSample.Size && innerBounds.Size == _innerSample.Size &&
            (Child is null ||
                _targetLayout is { } layout && InnerConstraints(layout, NonNegativeSize(innerBounds)) == _lastInnerConstraints))
        {
            // Position-only frames reuse the last real measure. Publish both positions together;
            // Arrange still compensates for moving ancestors even after this owner's run finishes.
            _outerSample = outerBounds;
            _innerSample = innerBounds;
            InvalidateArrange();
        }
        else InvalidateMeasure();
        _context?.InvalidateApproachPlacement();
        PublishGeometry();
    }

    private void PublishGeometry()
    {
        var value = _outer.Value;
        Rect? current = null;
        if (value is { } sample && _reference is { } reference)
        {
            var direct = AnimateMotionFrameOfReference ? default : LookaheadCoordinates.MotionOffset(this, reference);
            current = new Rect(sample.TopLeft + direct - _motionBasis, sample.Size);
        }
        SetAndRaise(CurrentBoundsProperty, ref _currentBounds, current);
        // Property listeners may invalidate or detach this node while CurrentBounds is raised.
        // Re-read the committed target so no obsolete target is republished after that callback.
        SetAndRaise(TargetBoundsProperty, ref _targetBounds, TargetBounds);
        SetAndRaise(IsRunningProperty, ref _isRunning, _outer.IsRunning || _inner.IsRunning);
    }

    private void EnsureScope()
    {
        if (_runScope is not null) return;
        if (AnimationScope.IsEnvironmentEnding(this)) return;
        if (TopLevel.GetTopLevel(this) is null) return;
        var motion = AnimationScope.Get(this);
        _scopeBinding.Reset();
        _scopeBinding.Bind(motion);
        _runScope = ObservedFrameScope.Faulting(motion);
    }

    /// <summary>Cancel both boundaries and initialize at the destination on the next layout.</summary>
    public void ResetAnimation()
    {
        VerifyAccess();
        Release();
        InvalidateMeasure();
    }

    void ILookaheadApproach.ResetApproach()
    {
        Release();
        BindContext(null);
    }

    private void Release()
    {
        _scopeBinding.Reset();
        _pendingMove = null;
        _motionBasis = default;
        ++_lifecycle;
        _outer.Reset();
        _inner.Reset();
        _targetLayout = null;
        _approachLayout = null;
        _reference = null;
        _lastInnerConstraints = null;
        _runScope = null;
        SetAndRaise(CurrentBoundsProperty, ref _currentBounds, null);
        SetAndRaise(TargetBoundsProperty, ref _targetBounds, null);
        SetAndRaise(IsRunningProperty, ref _isRunning, false);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        // Drop the subscription even after ResetAnimation has already released the scope
        // resource. An active flight retains its coordinate basis until the scope drain.
        if (_context is not null)
        {
            _context.TargetInvalidated -= ClearPublishedTarget;
        }
        _attached = false;
        if (_runScope is null)
        {
            BindContext(null);
        }
        ConstrainedMeasure.Forget(this);
        base.OnDetachedFromVisualTree(e);
    }

    ILookaheadMoveState? ILookaheadMoveParticipant.CaptureMove(LookaheadContext root)
    {
        if (_pendingMove is not null) throw new InvalidOperationException("This AnimatedBounds is already being moved.");
        if (_context != root || _reference is null || _outer.Value is null || _inner.Value is null) return null;
        return _pendingMove = new MoveState(this, root, _reference);
    }

    private sealed class MoveState : ILookaheadMoveState
    {
        private readonly AnimatedBounds _owner;
        private readonly LookaheadContext _context;
        private readonly Control _reference;
        private readonly List<MotionEdge> _before;
        private Vector _basisDelta;
        public bool FrameAdvanced { get; set; }
        private sealed record MotionEdge(Control Parent, Control Child, Vector Offset);

        public MoveState(AnimatedBounds owner, LookaheadContext root, Control reference)
        {
            _owner = owner;
            _context = root;
            _reference = reference;
            _before = owner.AnimateMotionFrameOfReference ? [] : MotionEdges();
        }

        private bool IsCurrent => ReferenceEquals(_owner._pendingMove, this);

        public string? CommitBlocker()
        {
            // An explicit Reset, scope/reference change, or failure already released this state.
            if (!IsCurrent) return null;
            if (FrameAdvanced) return "an animation frame ran inside the move callback";
            if (LookaheadScope.FindContext(_owner) != _context) return "a moved AnimatedBounds ended in another Lookahead domain";
            if ((_owner.ReferenceElement ?? _context.Owner) != _reference)
            {
                return "a moved AnimatedBounds changed its coordinate reference";
            }
            if (!_owner.GetVisualAncestors().Contains(_reference))
                return "a moved AnimatedBounds is no longer under its coordinate reference";
            if (!_owner.AnimateMotionFrameOfReference)
            {
                _basisDelta = default;
                var after = MotionEdges();
                // Only changed edges alter the basis. Scrolling an unchanged ancestor during the
                // edit still follows immediately, rather than being turned into layout animation.
                foreach (var edge in after)
                    if (!_before.Any(old => old.Parent == edge.Parent && old.Child == edge.Child)) _basisDelta += edge.Offset;
                foreach (var edge in _before)
                    if (!after.Any(next => next.Parent == edge.Parent && next.Child == edge.Child)) _basisDelta -= edge.Offset;
                var basis = _owner._motionBasis + _basisDelta;
                if (!double.IsFinite(basis.X) || !double.IsFinite(basis.Y))
                    throw new InvalidOperationException("Moving content produced a non-finite motion-frame basis.");
            }
            return null;
        }

        public void Commit()
        {
            if (!IsCurrent) return;
            _owner._pendingMove = null;
            if (!_owner.IsEffectivelyVisible) _owner.Release();
            else
            {
                // The drain that follows rebuilds the scope and resumes the flight there (Q-E).
                _owner._motionBasis += _basisDelta;
            }
            _owner._targetLayout = null;
            _owner._lastInnerConstraints = null;
            _owner.InvalidateMeasure();
            _owner.InvalidateArrange();
        }

        public void Cancel()
        {
            if (!IsCurrent) return;
            _owner.Release();
            _owner.BindContext(null);
            _owner.InvalidateMeasure();
            _owner.InvalidateArrange();
        }

        private List<MotionEdge> MotionEdges()
        {
            var result = new List<MotionEdge>();
            for (Visual? child = _owner; child != _reference;)
            {
                var parent = child?.GetVisualParent() ?? throw new InvalidOperationException("The move reference is no longer an ancestor.");
                if (parent is Control host && parent is ILookaheadMotionFrameProvider && child is Control content)
                    result.Add(new MotionEdge(host, content, LookaheadCoordinates.EdgeOffset(host, content)));
                child = parent;
            }
            return result;
        }
    }

    IEnumerable<Control> ILookaheadLayoutNode.LookaheadChildren => Child is { } child ? [child] : [];
    IEnumerable<AvaloniaProperty> ILookaheadLayoutNode.LookaheadProperties =>
        [TargetSizeProperty, IntermediateLayoutProperty];
    Size IConstrainedLayout.MeasureConstrained(LayoutConstraints constraints) => MeasureApproach(constraints);

    Size ILookaheadLayoutNode.MeasureLookahead(LookaheadLayoutBuilder builder, LayoutConstraints constraints)
    {
        var layout = MeasureLayout(constraints, builder.Measure);
        builder.SetLayoutData(this, layout);
        return layout.Layout.Size;
    }

    void ILookaheadLayoutNode.ArrangeLookahead(LookaheadLayoutBuilder builder, Rect bounds)
    {
        var layout = (TargetLayout)builder.GetLayoutData(this)!;
        var offset = layout.Layout.Place(new(layout.Layout.Size, layout.InnerSize, bounds.TopLeft, true));
        var inner = new Rect(bounds.TopLeft + new Vector(offset.X, offset.Y), layout.InnerSize);
        builder.SetLayoutData(this, layout with { InnerBounds = inner });
        if (Child is { } child) builder.Place(child, inner);
    }

    protected override Size MeasureCore(Size availableSize)
    {
        _context?.VerifyLayoutAllowed();
        return ConstrainedMeasure.TryMeasureCore(this, availableSize, out var desired)
            ? desired : base.MeasureCore(availableSize);
    }

    protected override void ArrangeCore(Rect finalRect)
    {
        if (ConstrainedMeasure.TryArrangeCore(this, finalRect, ArrangeOverride, out var bounds))
        {
            Bounds = bounds;
        }
        else
        {
            base.ArrangeCore(finalRect);
        }
    }
}
