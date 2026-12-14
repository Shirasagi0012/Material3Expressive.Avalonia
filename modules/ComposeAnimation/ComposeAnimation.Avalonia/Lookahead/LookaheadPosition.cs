using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using ComposeAnimation.Runtime;

namespace ComposeAnimation;

/// <summary>
/// Placement-only animation inside an explicit LookaheadRoot. Layout reserves the destination
/// slot while real Bounds follow the trajectory. Outside a root, placement is immediate.
/// Cooperative motion-frame offsets follow immediately. No reference selection or render-transform conversion is provided.
/// </summary>
public sealed class LookaheadPosition : Decorator, ILookaheadLayoutNode, ILookaheadPlacementApproach, ILookaheadPlacementHost, IAnimationScopeHost
{
    public static readonly StyledProperty<IFiniteAnimationSpec<Point>> AnimationSpecProperty =
        AvaloniaProperty.Register<LookaheadPosition, IFiniteAnimationSpec<Point>>(nameof(AnimationSpec),
            new SpringSpec<Point>(stiffness: Spring.StiffnessMediumLow, visibilityThreshold: VisibilityThresholds.Point),
            validate: value => value is not null);
    public IFiniteAnimationSpec<Point> AnimationSpec
    {
        get => GetValue(AnimationSpecProperty);
        set => SetValue(AnimationSpecProperty, value);
    }

    // The scope the animatable's runs use; replaced together with it.
    private FrameScope? _runScope;
    private long _generation;
    private Animatable<Point>? _position;
    private readonly ScopeResumeBinding _scopeBinding;
    private bool _attached;
    private LookaheadContext? _context;
    private Point _target;

    public LookaheadPosition()
    {
        _scopeBinding = new ScopeResumeBinding(this, () => _attached, Reset);
    }

    // D17: a rebuild while attached keeps the animatable (value and velocity where the cancelled
    // run stopped) and the target; re-run toward the target in the replacement scope. A real
    // lookahead context change still resets (it is not a scope rebuild).
    void IAnimationScopeHost.OnScopeChanged(AnimationScopeChangedEventArgs e)
        => _scopeBinding.Handle(e,
            onResume: motion =>
            {
                if (_position is not { } animatable) return false;
                _runScope = motion;
                if (animatable.Value != _target) _ = Animate(animatable, _target);
                return true;
            },
            onLost: Reset,
            // Intentional: a placement-only host also invalidates the domain's approach placement.
            invalidate: _ =>
            {
                _context?.InvalidateApproachPlacement();
                InvalidateMeasure();
            });

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _attached = true;
        base.OnAttachedToVisualTree(e);
    }

    Point ILookaheadPlacementApproach.ApproachPosition(LookaheadContext root, Point target)
    {
        if (_context != root) Reset();
        _context = root;
        if (_position is null)
        {
            var scope = TopLevel.GetTopLevel(this) is not null && !AnimationScope.IsEnvironmentEnding(this)
                ? AnimationScope.Get(this) : null;
            if (scope is null)
            {
                return target + LookaheadCoordinates.MotionOffset(this, root.Owner);
            }
            _target = target;
            _position = new Animatable<Point>(new PointConverter(), target,
                VisibilityThresholds.Point, "Lookahead position");
            _runScope = scope;
            _position.PropertyChanged += PositionChanged;
            _scopeBinding.Reset();
            _scopeBinding.Bind(scope);
        }
        if (_target != target)
        {
            _target = target;
            _ = Animate(_position, target);
        }
        return _position.Value + LookaheadCoordinates.MotionOffset(this, root.Owner);
    }

    private async Task Animate(Animatable<Point> position, Point target)
    {
        var generation = ++_generation;
        var scope = _runScope!;
        try
        {
            await position.AnimateToAsync(scope, target, AnimationSpec);
        }
        catch (Exception error)
        {
            if (generation != _generation || !ReferenceEquals(_position, position))
            {
                return;
            }
            if (error is OperationCanceledException && scope.Lifetime.IsCancellationRequested)
            {
                return;
            }
            // A broken spec must not leave the content stranded mid-flight. Keep this
            // destination as the starting point for the next, distinct placement.
            await position.SnapToAsync(target);
            AnimationScope.ReportError(this, error);
        }
    }

    private void PositionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(Animatable<Point>.Value) && _position is { } position &&
            (!double.IsFinite(position.Value.X) || !double.IsFinite(position.Value.Y)))
        {
            throw new InvalidOperationException("LookaheadPosition animation produced a non-finite position.");
        }
        if (e.PropertyName is nameof(Animatable<Point>.Value) or nameof(Animatable<Point>.IsRunning))
        {
            _context?.InvalidateApproachPlacement();
        }
    }

    private void Reset()
    {
        _scopeBinding.Reset();
        ++_generation;
        if (_position is { } position)
        {
            _position = null;
            position.PropertyChanged -= PositionChanged;
            position.Stop();
        }
        _runScope = null;
        _context = null;
    }

    void ILookaheadApproach.ResetApproach() => Reset();

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        // The measure request belongs to this parent. Scope drain owns animation cleanup or resume.
        _attached = false;
        ConstrainedMeasure.Forget(this);
        base.OnDetachedFromVisualTree(e);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Child is { } child) LookaheadPlacement.ArrangeChild(this, child, new Rect(finalSize));
        return finalSize;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        CheckPlacement();
        return Child is { } child ? ConstrainedMeasure.Measure(child, availableSize) : default;
    }

    private void CheckPlacement()
    {
        CheckPadding();
        var context = LookaheadScope.FindParticipatingContext(this);
        if (_context is not null && _context != context)
        {
            Reset();
        }
        if (context is not null &&
            (this.GetVisualParent() is not ILookaheadPlacementHost || LookaheadRoot.TargetForCurrentPass(this) is null))
        {
            throw new NotSupportedException("LookaheadPosition requires a registered target and an ILookaheadPlacementHost parent that uses LookaheadPlacement.ArrangeChild.");
        }
    }

    private void CheckPadding()
    {
        if (Padding != default)
        {
            throw new NotSupportedException("LookaheadPosition does not support Padding. Use child Margin.");
        }
    }

    IEnumerable<Control> ILookaheadLayoutNode.LookaheadChildren => Child is { } child ? [child] : [];
    Size ILookaheadLayoutNode.MeasureLookahead(LookaheadLayoutBuilder builder, LayoutConstraints constraints)
    {
        CheckPadding();
        return Child is { } child ? builder.MeasureChild(child, constraints) : constraints.MinSize;
    }
    Size IConstrainedLayout.MeasureConstrained(LayoutConstraints constraints)
    {
        CheckPlacement();
        return Child is { } child ? ConstrainedMeasure.MeasureChild(child, constraints) : constraints.MinSize;
    }
    void ILookaheadLayoutNode.ArrangeLookahead(LookaheadLayoutBuilder builder, Rect bounds)
    {
        if (Child is { } child) builder.Place(child, bounds);
    }

    protected override Size MeasureCore(Size availableSize)
        => ConstrainedMeasure.TryMeasureCore(this, availableSize, out var desired)
            ? desired : base.MeasureCore(availableSize);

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
