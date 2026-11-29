// Fixed PaneExpansionState.kt. Apache-2.0.
using Avalonia;
using ComposeAnimation;
using ComposeAnimation.Runtime;
using Material3Expressive.Foundation;

namespace Material3Expressive.Components;

public abstract record PaneExpansionAnchor
{
    private PaneExpansionAnchor() { }
    public sealed record Proportion(float Fraction) : PaneExpansionAnchor;
    public sealed record Offset : PaneExpansionAnchor
    {
        internal Offset(double distance, bool fromEnd)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(distance);
            if (!double.IsFinite(distance)) throw new ArgumentOutOfRangeException(nameof(distance));
            Distance = distance;
            IsFromEnd = fromEnd;
        }
        public double Distance { get; }
        public bool IsFromEnd { get; }
    }

    public static Offset FromStart(double distance) => new(distance, false);
    public static Offset FromEnd(double distance) => new(distance, true);

    internal int Position(int width, float density, bool rtl)
    {
        var position = this switch
        {
            Proportion p => Math.Clamp(MathUtils.RoundToInt(width * p.Fraction), 0, width),
            Offset o => o.IsFromEnd ? width - MathUtils.DipToPx((float)o.Distance, density) : MathUtils.DipToPx((float)o.Distance, density),
            _ => throw new InvalidOperationException()
        };
        return rtl ? width - position : position;
    }
}

public sealed class PaneExpansionState : AvaloniaObject
{
    public const int Unspecified = -1;
    private static readonly SpringSpec<float> DefaultSpec = new(.8f, 380f, 1f);
    public static readonly DirectProperty<PaneExpansionState, PaneExpansionAnchor?> CurrentAnchorProperty =
        AvaloniaProperty.RegisterDirect<PaneExpansionState, PaneExpansionAnchor?>(nameof(CurrentAnchor), s => s.CurrentAnchor);
    private readonly PaneExpansionAnchor[] _anchors;
    private readonly IFiniteAnimationSpec<float> _spec;
    private PaneExpansionAnchor? _anchor;
    private int _requestedWidth = Unspecified;
    private float _density;
    private bool _rtl;
    private int _width = Unspecified;
    private WeakReference<ThreePaneScaffold>? _owner;
    private CancellationTokenSource? _motion;
    internal int MeasuredOffset { get; set; } = Unspecified;
    internal int DraggingOffset { get; private set; } = Unspecified;
    private readonly Func<float, float>? _consumeDragDelta;
    internal bool IsDragging { get; private set; }
    internal bool IsDraggingOrSettling => IsDragging || _motion is not null;
    internal int FirstPaneWidth => _width == Unspecified || _requestedWidth == Unspecified ? Unspecified : Math.Clamp(_requestedWidth, 0, _width);
    internal float FirstPaneProportion { get; private set; } = float.NaN;
    public bool IsUnspecified => FirstPaneWidth == Unspecified && float.IsNaN(FirstPaneProportion) && DraggingOffset == Unspecified;
    public PaneExpansionAnchor? CurrentAnchor => _anchor;

    public PaneExpansionState() : this([]) { }
    public PaneExpansionState(IEnumerable<PaneExpansionAnchor> anchors, int initialAnchoredIndex = Unspecified,
        IFiniteAnimationSpec<float>? anchoringAnimationSpec = null, Func<float, float>? consumeDragDelta = null)
    {
        _anchors = anchors.ToArray();
        _anchor = initialAnchoredIndex == Unspecified ? null : _anchors[initialAnchoredIndex];
        _spec = anchoringAnimationSpec ?? DefaultSpec;
        _consumeDragDelta = consumeDragDelta;
    }

    internal PaneExpansionAnchor? NextAnchor
    {
        get
        {
            if (_width == Unspecified || _anchors.Length == 0) return null;
            var offset = DraggingOffset == Unspecified ? MeasuredOffset : DraggingOffset;
            return _anchors.OrderBy(Position).FirstOrDefault(anchor => Position(anchor) > offset) ?? _anchors[0];
        }
    }

    public void SetFirstPaneWidth(int pixels)
    {
        ResetSizing();
        _requestedWidth = pixels;
        SetAndRaise(CurrentAnchorProperty, ref _anchor, null);
        Invalidate();
    }

    public void SetFirstPaneProportion(float proportion)
    {
        if (!(proportion is >= 0 and <= 1)) throw new ArgumentOutOfRangeException(nameof(proportion));
        ResetSizing();
        FirstPaneProportion = proportion;
        SetAndRaise(CurrentAnchorProperty, ref _anchor, null);
        Invalidate();
    }

    public void Clear()
    {
        ResetSizing();
        Invalidate();
    }

    private void ResetSizing()
    {
        StopMotion();
        _requestedWidth = DraggingOffset = Unspecified;
        FirstPaneProportion = float.NaN;
    }

    private void Invalidate()
    {
        if (_owner?.TryGetTarget(out var owner) == true) owner.InvalidateArrange();
    }

    internal void OnMeasured(ThreePaneScaffold owner, int width, float density, bool rtl)
    {
        if (_owner?.TryGetTarget(out var previous) != true || previous != owner) _owner = new(owner);
        if (_width == width && _density == density && _rtl == rtl) return;
        (_width, _density, _rtl) = (width, density, rtl);
        if (!IsDraggingOrSettling && CurrentAnchor is { } anchor) SetOffset(Position(anchor));
        else if (DraggingOffset != Unspecified) SetOffset(DraggingOffset);
    }

    internal void Detach(ThreePaneScaffold owner)
    {
        if (_owner?.TryGetTarget(out var attached) != true || attached != owner) return;
        StopMotion();
        _owner = null;
        _width = MeasuredOffset = Unspecified;
    }

    private int Position(PaneExpansionAnchor anchor) => anchor.Position(_width, _density, _rtl);
    private void SetOffset(int offset)
    {
        var clamped = Math.Clamp(offset, 0, _width);
        if (DraggingOffset == clamped) return;
        MeasuredOffset = DraggingOffset = clamped;
    }

    private void StopMotion()
    {
        var old = _motion;
        _motion = null;
        old?.Cancel();
    }

    internal void BeginDrag()
    {
        StopMotion();
        IsDragging = true;
        Invalidate();
    }

    internal void DragBy(float delta)
    {
        var remaining = _consumeDragDelta?.Invoke(delta) ?? delta;
        if (MeasuredOffset == Unspecified) return;
        SetOffset((int)(MeasuredOffset + remaining));
        Invalidate();
    }

    internal async Task EndDragAsync(float velocity, bool cancel)
    {
        IsDragging = false;
        Invalidate();
        if (cancel || _anchors.Length == 0 || _owner is null || !_owner.TryGetTarget(out var owner)) return;

        using var scope = AnimationScope.Get(owner).CreateChild("Pane expansion fling");
        using var run = new CancellationTokenSource();
        StopMotion();
        _motion = run;
        try
        {
            if (MathF.Abs(velocity) > 1)
            {
                var last = 0f;
                var animation = new AnimationState<float>(new FloatConverter(), 0, AnimationVector.From([velocity]));
                await SuspendAnimation.AnimateDecayAsync(scope, animation, DecayAnimationSpec.SplineBasedDecay<float>(_density), block: frame =>
                {
                    var delta = frame.Value - last;
                    var before = DraggingOffset;
                    DragBy(delta);
                    last = frame.Value;
                    velocity = frame.Velocity;
                    if (MathF.Abs(delta - (DraggingOffset - before)) > .5f) frame.CancelAnimation();
                }, cancellationToken: run.Token);
            }
            if (_motion != run || run.IsCancellationRequested) return;
            int Distance(PaneExpansionAnchor anchor)
            {
                var delta = Position(anchor) - MeasuredOffset;
                if (velocity <= -200) delta = -delta;
                if (MathF.Abs(velocity) < 200) return Math.Abs(delta);
                return delta < 0 ? _width - delta : delta;
            }
            // The upstream packed positions sort by position then original index before minBy.
            var next = _anchors.OrderBy(Position).MinBy(Distance)!;
            _motion = null;
            await AnimateToAsync(next, velocity);
        }
        finally
        {
            if (_motion == run) { _motion = null; Invalidate(); }
        }
    }

    public async Task AnimateToAsync(PaneExpansionAnchor anchor, float initialVelocity = 0, CancellationToken cancellationToken = default)
    {
        if (!_anchors.Contains(anchor)) throw new ArgumentException("Anchor must belong to this state.", nameof(anchor));
        cancellationToken.ThrowIfCancellationRequested();
        StopMotion();
        SetAndRaise(CurrentAnchorProperty, ref _anchor, anchor);
        if (_owner is null || !_owner.TryGetTarget(out var owner)) return;
        var target = Position(anchor);
        using var scope = AnimationScope.Get(owner).CreateChild("Pane expansion");
        using var motion = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _motion = motion;
        try
        {
            await SuspendAnimation.AnimateAsync(scope, new FloatConverter(), (float)MeasuredOffset, target, initialVelocity, _spec,
                (value, _) => { SetOffset((int)value); Invalidate(); }, motion.Token);
        }
        finally
        {
            if (_motion == motion)
            {
                SetOffset(target);
                _motion = null;
                Invalidate();
            }
        }
    }
}
