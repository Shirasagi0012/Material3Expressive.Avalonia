using System.ComponentModel;
using Avalonia;
using Avalonia.Layout;
using Avalonia.Media;
using ComposeAnimation.Runtime;
using DoubleConverter = ComposeAnimation.Runtime.DoubleConverter;

namespace ComposeAnimation;

/// <summary>One effect owner's persistent enter/exit state; independent of its current visual layout.</summary>
internal sealed class EnterExitMotion : IDisposable
{
    private readonly IDisposable _scopeRegistration;
    private readonly Transition<EnterExitState>.DeferredAnimation<double> _opacityAnimation;
    private readonly Transition<EnterExitState>.DeferredAnimation<Color> _veilAnimation;
    private readonly Transition<EnterExitState>.DeferredAnimation<double> _scaleAnimation;
    private readonly Transition<EnterExitState>.DeferredAnimation<Point> _transformOriginAnimation;
    private readonly Transition<EnterExitState>.DeferredAnimation<Vector> _slideOffsetAnimation;
    private readonly VectorConverter _offsetConverter = new();
    private readonly SizeConverter _sizeConverter = new();
    private readonly Transition<EnterExitState>.DeferredAnimation<Size> _sizeAnimation;
    private readonly Transition<EnterExitState>.DeferredAnimation<Vector> _alignmentOffsetAnimation;
    private EnterTransition? _enterDeclaration;
    private ExitTransition? _exitDeclaration;
    private EnterExitEffects _declaredEnter = new();
    private EnterExitEffects _declaredExit = new();
    private EnterExitEffects _activeEnter = new();
    private EnterExitEffects _activeExit;
    internal EnterExitEffects ActiveExit => _activeExit;
    private IFiniteAnimationSpec<double>? _alphaSpecOverride;
    private TransitionPreparationLease? _configurationPreparation;
    private Size _referenceContentSize;
    private VisibilityAlignment? _currentAlignment;
    private (EnterExitState Current, EnterExitState Target, bool Seeking, bool Pending, EnterExitState PendingState) _phase;
    private bool _effectsDirty = true;
    private bool _reservingPreparation;
    private bool _disposed;
    private MutableTransform? _manualInput;
    private MutableTransformState? _manual;
    internal MutableTransformState? Manual => _manual;
    internal bool IsReturningToRest => _manual is { ReleasedTo: EnterExitState.Visible } &&
        (_opacityAnimation.Current is { IsFinished: false } || _scaleAnimation.Current is { IsFinished: false } ||
         _slideOffsetAnimation.Current is { IsFinished: false } || _transformOriginAnimation.Current is { IsFinished: false });
    private TransformValues Overrides => _manual is { IsMutating: true } manual ? manual.Current : default;

    internal AnimatedVisibilityScope Scope { get; }
    private Transition<EnterExitState> Transition => Scope.Transition;
    internal double Opacity => Math.Clamp(Overrides.Alpha ?? _opacityAnimation.Current?.Value ?? 1, 0, 1);
    internal Color Veil => Overrides.Veil ?? _veilAnimation.Current?.Value ?? default;
    internal bool VeilMatchesParent => (_activeEnter.Veil ?? _activeExit.Veil)?.MatchParentSize
        ?? _manual?.VeilMatchesParent ?? false;
    internal double Scale => Overrides.Scale ?? _scaleAnimation.Current?.Value ?? 1;
    internal Point TransformOrigin => Overrides.Origin ?? _transformOriginAnimation.Current?.Value ?? new Point(0.5, 0.5);
    internal Vector SlideOffset => Overrides.Offset ?? _slideOffsetAnimation.Current?.Value ?? default;
    internal bool ChangesSize => _activeEnter.ChangeSize is { } || _activeExit.ChangeSize is { };

    internal bool ClipsToBounds => ChangesSize &&
        _activeEnter.ChangeSize?.Clip != false && _activeExit.ChangeSize?.Clip != false;

    internal event Action? MeasureInvalidated;
    internal event Action? ArrangeInvalidated;
    internal event Action? VisualInvalidated;

    internal EnterExitMotion(AnimatedVisibilityScope scope, string? label, EnterExitEffects? retainedExit = null)
    {
        Scope = scope;
        _activeExit = retainedExit ?? new EnterExitEffects();
        label ??= "Visibility";
        _opacityAnimation = Transition.CreateDeferredAnimation(new DoubleConverter(), $"{label} alpha");
        _veilAnimation = Transition.CreateDeferredAnimation(new Runtime.ColorConverter(), $"{label} veil");
        _scaleAnimation = Transition.CreateDeferredAnimation(new DoubleConverter(), $"{label} scale");
        _transformOriginAnimation = Transition.CreateDeferredAnimation(new PointConverter(), $"{label} origin");
        _slideOffsetAnimation = Transition.CreateDeferredAnimation(_offsetConverter, $"{label} offset");
        _sizeAnimation = Transition.CreateDeferredAnimation(_sizeConverter, $"{label} size");
        _alignmentOffsetAnimation = Transition.CreateDeferredAnimation(_offsetConverter, $"{label} alignment offset");
        _scopeRegistration = scope.Own(this);
        _phase = ReadPhase();
        Transition.TargetChanging += PrepareConfiguration;
        Transition.PhaseChanged += PhaseChanged;
        Transition.AnimationsReconfiguring += UpdateActiveEffects;
    }

    internal void UpdateMutableTransform(MutableTransform? declaration)
    {
        if (ReferenceEquals(_manualInput, declaration)) return;
        if (_manualInput is { }) _manualInput.Changed -= InvalidateTransform;
        _manualInput = declaration;
        if (declaration is { }) declaration.Changed += InvalidateTransform;
        InvalidateTransform();
    }

    // combined* samples the values used at placement. A frame-committed release may
    // have advanced the automatic animation without displaying that sample yet.
    internal void CapturePlacement()
    {
        if (_manual is { IsMutating: true } manual)
            manual.Handoff = new(Opacity, Scale, TransformOrigin, SlideOffset, Veil);
    }

    private void InvalidateTransform()
    {
        if (!_disposed && Transition.HasPendingTargetState) MeasureInvalidated?.Invoke();
    }

    internal void UpdateTransitions(EnterTransition enter, ExitTransition exit,
        IFiniteAnimationSpec<double>? alphaSpecOverride = null)
    {
        if (ReferenceEquals(enter, _enterDeclaration) && ReferenceEquals(exit, _exitDeclaration) &&
            ReferenceEquals(alphaSpecOverride, _alphaSpecOverride)) return;
        _enterDeclaration = enter;
        _exitDeclaration = exit;
        _declaredEnter = EnterExitEffects.Read(enter);
        _declaredExit = EnterExitEffects.Read(exit);
        _alphaSpecOverride = alphaSpecOverride;
        _effectsDirty = true;
        MeasureInvalidated?.Invoke();
    }

    private (EnterExitState, EnterExitState, bool, bool, EnterExitState) ReadPhase()
        => (Transition.CurrentState,
            Transition.TargetState,
            Transition.IsSeeking,
            Transition.HasPendingTargetState,
            Transition.PendingTargetState);

    private void PhaseChanged()
    {
        if (_disposed) return;
        if (_manual is { IsMutating: true } && !Transition.HasPendingTargetState)
            PrepareConfiguration();
        if (_phase == ReadPhase()) return;

        _phase = ReadPhase();
        _effectsDirty = true;
        MeasureInvalidated?.Invoke();
    }

    private void PrepareConfiguration()
    {
        if (_disposed || _reservingPreparation) return;

        _reservingPreparation = true;
        try
        {
            if (!Transition.IsSeeking && _configurationPreparation?.IsActive != true)
                _configurationPreparation = Transition.BeginLayoutPreparation();
            MeasureInvalidated?.Invoke();
        }
        finally
        {
            _reservingPreparation = false;
        }
    }

    internal void ConfigureAnimations(Size measuredContentSize, Size? targetContentSize, double layoutScale,
        bool useLayoutRounding)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _sizeConverter.LayoutScale = _offsetConverter.LayoutScale = useLayoutRounding ? layoutScale : 0;
        _referenceContentSize = targetContentSize ?? measuredContentSize;
        MutableTransformState? handoff = null;
        if (Transition.HasPendingTargetState && _manualInput is { } input && !Transition.IsSeeking)
        {
            if (_manual is not { IsMutating: true }) _manual = new();
            _manual.Evaluate(input, _referenceContentSize, OriginFraction, _offsetConverter);
        }
        else if (_manual is { IsMutating: true } manual && !Transition.IsSeeking)
        {
            manual.Release(Transition.TargetState);
            handoff = manual;
            _effectsDirty = true;
        }
        UpdateActiveEffects();

        if (Transition.CurrentState == Transition.TargetState) _currentAlignment = null;
        else _currentAlignment ??= Alignment ?? VisibilityAlignment.TopStart;

        // Deferred effects defined by a single layout share the same play time. Publish
        // duration changes only after the complete set has joined the timeline.
        if (Transition.IsScopedSeek && Transition.IsSeeking)
            Transition.Mutate(() => ConfigureChannels(layoutScale, null));
        else
            ConfigureChannels(layoutScale, handoff);
    }

    private void ConfigureChannels(double layoutScale, MutableTransformState? handoff)
    {
        if (_disposed) return;
        Configure(_opacityAnimation, _activeEnter.Fade is not null || _activeExit.Fade is not null,
            segment => _alphaSpecOverride ??
                (IsEntering(segment) ? _activeEnter.Fade?.Spec
                    : IsExiting(segment) ? _activeExit.Fade?.Spec
                    : null) ?? EnterExitEffects.Spring<double>(),
            state => state switch {
                EnterExitState.PreEnter => _activeEnter.Fade?.Alpha ?? 1,
                EnterExitState.PostExit => _activeExit.Fade?.Alpha ?? 1,
                _ => 1
            }, handoff?.Handoff.Alpha);

        Configure(_veilAnimation, _activeEnter.Veil is not null || _activeExit.Veil is not null,
            segment => (IsEntering(segment) ? _activeEnter.Veil?.Spec
                : IsExiting(segment) ? _activeExit.Veil?.Spec
                : null) ?? EnterExitEffects.Spring<Color>(),
            state => state switch {
                EnterExitState.PreEnter => _activeEnter.Veil?.InitialColor ?? default,
                EnterExitState.PostExit => _activeExit.Veil?.TargetColor ?? default,
                _ => _activeEnter.Veil?.TargetColor ?? _activeExit.Veil?.InitialColor ?? default
            }, handoff?.Handoff.Veil);

        var scales = _activeEnter.Scale is not null || _activeExit.Scale is not null;
        Configure(_scaleAnimation, scales, segment =>
                (IsEntering(segment) ? _activeEnter.Scale?.Spec
                    : IsExiting(segment) ? _activeExit.Scale?.Spec
                    : null) ?? new SpringSpec<double>(stiffness: Spring.StiffnessMediumLow, visibilityThreshold: 0.002),
            state => state switch {
                EnterExitState.PreEnter => _activeEnter.Scale?.Scale ?? 1,
                EnterExitState.PostExit => _activeExit.Scale?.Scale ?? 1,
                _ => 1
            }, handoff?.Handoff.Scale, handoff?.ScaleVelocity);

        Configure(_transformOriginAnimation, scales || _manual?.Current.Origin is not null,
            _ => new SpringSpec<Point>(visibilityThreshold: new Point(0.01, 0.01)),
            state => OriginFraction(state switch {
                EnterExitState.PreEnter => _activeEnter.Scale?.Origin ?? _activeExit.Scale?.Origin,
                EnterExitState.PostExit => _activeExit.Scale?.Origin,
                _ => Transition.CurrentState == EnterExitState.PreEnter
                    ? _activeEnter.Scale?.Origin ?? _activeExit.Scale?.Origin
                    : _activeExit.Scale?.Origin ?? _activeEnter.Scale?.Origin
            } ?? RelativePoint.Center), handoff?.Handoff.Origin);

        SpringSpec<Vector> DefaultOffsetSpring() => new(stiffness: Spring.StiffnessMediumLow,
            visibilityThreshold: VisibilityThresholds.IntOffset(layoutScale)) { UseFloatPrecision = true };

        Configure(_slideOffsetAnimation, _activeEnter.Slide is not null || _activeExit.Slide is not null,
            segment => (IsEntering(segment) ? _activeEnter.Slide?.Spec
                : IsExiting(segment) ? _activeExit.Slide?.Spec
                : null) ?? DefaultOffsetSpring(),
            state => Checked(state switch {
                EnterExitState.PreEnter => _activeEnter.Slide?.Offset(_referenceContentSize) ?? default,
                EnterExitState.PostExit => _activeExit.Slide?.Offset(_referenceContentSize) ?? default,
                _ => default
            }), handoff?.Handoff.Offset, handoff?.OffsetVelocity);

        Configure(_sizeAnimation, ChangesSize, segment =>
            Transition is { CurrentState: EnterExitState.Visible, TargetState: EnterExitState.Visible }
                ? new SnapSpec<Size>()
                : (IsEntering(segment) ? _activeEnter.ChangeSize?.Spec
                    : IsExiting(segment) ? _activeExit.ChangeSize?.Spec
                    : null) ?? new SpringSpec<Size>(stiffness: Spring.StiffnessMediumLow,
                        visibilityThreshold: VisibilityThresholds.IntSize(layoutScale))
                        { UseFloatPrecision = true }, SizeByState);

        Configure(_alignmentOffsetAnimation, ChangesSize, _ => DefaultOffsetSpring(), AlignmentOffsetByState);

        TransitionPreparationLease? preparation = _configurationPreparation;
        _configurationPreparation = null;
        preparation?.Dispose();
    }

    private void UpdateActiveEffects()
    {
        if (_disposed) return;
        if (_phase != ReadPhase())
        {
            _phase = ReadPhase();
            _effectsDirty = true;
        }

        // DeferredTransitionCleanupEffect ends handoff at rest or on a direct reversal.
        // Keep the live channel, whose current value is now the new start.
        if (Transition.IsSeeking || _manual?.ReleasedTo is { } target &&
            (target != Transition.TargetState || Transition.CurrentState == Transition.TargetState))
            _manual = null;

        if (_effectsDirty)
        {
            _effectsDirty = false;
            // EnterExitTransition.kt trackActiveEnter/trackActiveExit. Keep unfinished effects
            // across reversal; old exit channels return to their neutral values before replacement.
            if (Transition is { CurrentState: EnterExitState.Visible, TargetState: EnterExitState.Visible })
            {
                _activeEnter = Transition.IsSeeking ? _declaredEnter : new EnterExitEffects();
                _activeExit = Transition.IsSeeking ? _declaredExit : new EnterExitEffects();
            }
            else
            {
                if (Transition.TargetState != EnterExitState.PostExit)
                {
                    if (_manual is { IsMutating: false } enter) _activeEnter = _activeEnter.Overlay(enter.HandoffEffects(true));
                    _activeEnter = _activeEnter.Overlay(_declaredEnter);
                }

                if (Transition.TargetState != EnterExitState.Visible)
                {
                    // trackActiveExit preserves an ongoing exit during manual preview.
                    // SynchronizeWithParent updates the projected target before its pending flag.
                    var preview = _manualInput is not null && (Transition.HasPendingTargetState ||
                        Transition.TargetState == EnterExitState.PreEnter);
                    EnterExitEffects neutralExit = preview ? _activeExit : _activeExit with {
                        Fade = _activeExit.Fade is { } fade ? fade with { Alpha = 1 } : null,
                        Veil = _activeExit.Veil is { } veil ? veil with { TargetColor = veil.InitialColor } : null,
                        Scale = _activeExit.Scale is { } scale ? scale with { Scale = 1 } : null,
                        Slide = _activeExit.Slide is { } slide ? slide with { Offset = static _ => default } : null,
                        ChangeSize = _activeExit.ChangeSize is { } size ? size with { Size = static size => size } : null
                    };
                    if (_manual is { IsMutating: false } exit) neutralExit = neutralExit.Overlay(exit.HandoffEffects(false));
                    _activeExit = neutralExit.Overlay(_declaredExit);
                }
            }
        }
    }

    private static bool IsEntering(TransitionSegment<EnterExitState> segment)
        => segment is { InitialState: EnterExitState.PreEnter, TargetState: EnterExitState.Visible };

    private static bool IsExiting(TransitionSegment<EnterExitState> segment)
        => segment is { InitialState: EnterExitState.Visible, TargetState: EnterExitState.PostExit };

    private VisibilityAlignment? Alignment => IsEntering(Transition.Segment)
        ? _activeEnter.ChangeSize?.Alignment ?? _activeExit.ChangeSize?.Alignment
        : _activeExit.ChangeSize?.Alignment ?? _activeEnter.ChangeSize?.Alignment;

    private Size SizeByState(EnterExitState state)
    {
        Size size = state switch {
            EnterExitState.PreEnter => _activeEnter.ChangeSize?.Size(_referenceContentSize) ?? _referenceContentSize,
            EnterExitState.PostExit => _activeExit.ChangeSize?.Size(_referenceContentSize) ?? _referenceContentSize,
            _ => _referenceContentSize
        };
        if (!Double.IsFinite(size.Width) || !Double.IsFinite(size.Height) || size.Width < 0 || size.Height < 0)
            throw new ArgumentOutOfRangeException(nameof(size), "Visibility sizes must be finite and non-negative.");

        return size;
    }

    private Vector AlignmentOffsetByState(EnterExitState state)
    {
        if (state != EnterExitState.PostExit || _currentAlignment is not { } current ||
            Alignment is not { } target || current == target || _activeExit.ChangeSize is not { } changeSize)
            return default;
        Size endSize = changeSize.Size(_referenceContentSize);
        return AlignedPosition(endSize, target) - AlignedPosition(endSize, current);
    }

    private Point OriginFraction(RelativePoint origin)
        => origin.Unit == RelativeUnit.Relative ? origin.Point : new Point(
            _referenceContentSize.Width == 0 ? 0 : origin.Point.X / _referenceContentSize.Width,
            _referenceContentSize.Height == 0 ? 0 : origin.Point.Y / _referenceContentSize.Height);

    private Vector Checked(Vector offset)
    {
        EnterExitEffects.Finite(offset.X);
        EnterExitEffects.Finite(offset.Y);
        return _offsetConverter.Project(offset);
    }

    internal Size GetAnimatedSize(Size measuredContentSize)
        => ChangesSize && _sizeAnimation.Current is { Value: var size } ? new Size(Math.Max(0, size.Width), Math.Max(0, size.Height))
            : measuredContentSize;

    internal Point GetContentOffset(Size layoutSize)
        => (ChangesSize && _currentAlignment is { } alignment
                ? AlignedPosition(layoutSize, alignment) : default)
          + (_alignmentOffsetAnimation.Current?.Value ?? default);

    private Point AlignedPosition(Size layoutSize, VisibilityAlignment alignment)
    {
        var point = Align(_referenceContentSize, layoutSize, alignment, FlowDirection.LeftToRight);
        var scale = _sizeConverter.LayoutScale;
        // BiasAlignment resolves each physical half-pixel towards positive infinity.
        return scale > 0 ? new Point(Math.Floor(point.X * scale + .5) / scale,
            Math.Floor(point.Y * scale + .5) / scale) : point;
    }

    internal Point AlignmentOffset(Size available, Size full, FlowDirection flowDirection)
        => ChangesSize ? Align(full, available, _currentAlignment ?? Alignment ?? VisibilityAlignment.TopStart, flowDirection)
            : default;

    // Also used by AnimatedContent's container geometry; flow direction there remains explicit.
    internal static Point Align(Size child, Size available, VisibilityAlignment alignment, FlowDirection flowDirection)
    {
        double x = alignment switch {
            VisibilityAlignment.TopStart or VisibilityAlignment.Start or VisibilityAlignment.BottomStart => 0d,
            VisibilityAlignment.TopEnd or VisibilityAlignment.End or VisibilityAlignment.BottomEnd => 1d,
            _ => 0.5
        };
        double y = alignment switch {
            VisibilityAlignment.TopStart or VisibilityAlignment.Top or VisibilityAlignment.TopEnd => 0d,
            VisibilityAlignment.BottomStart or VisibilityAlignment.Bottom or VisibilityAlignment.BottomEnd => 1d,
            _ => 0.5
        };

        if (flowDirection == FlowDirection.RightToLeft) x = 1 - x;

        return new Point((available.Width - child.Width) * x, (available.Height - child.Height) * y);
    }

    private void Configure<T>(Transition<EnterExitState>.DeferredAnimation<T> channel, bool active,
        Func<TransitionSegment<EnterExitState>, IFiniteAnimationSpec<T>> spec, Func<EnterExitState, T> target,
        T? initial = null, AnimationVector? velocity = null) where T : struct
    {
        if (!active)
        {
            Release(channel);
            return;
        }

        var existing = channel.Current;
        var animation = initial is { } value
            ? channel.Animate(spec, value, velocity, target)
            : channel.Animate(spec, target);
        if (existing is null) animation.PropertyChanged += AnimationChanged;
    }

    private void Release<T>(Transition<EnterExitState>.DeferredAnimation<T> channel)
    {
        if (channel.Current is not { } animation) return;
        animation.PropertyChanged -= AnimationChanged;
        channel.Clear();
    }

    private void AnimationChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_disposed || e.PropertyName != "Value") return;

        if (ReferenceEquals(sender, _sizeAnimation.Current))
            MeasureInvalidated?.Invoke();
        else if (ReferenceEquals(sender, _alignmentOffsetAnimation.Current) || _manual is { IsMutating: true })
            ArrangeInvalidated?.Invoke();
        else VisualInvalidated?.Invoke();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_manualInput is { }) _manualInput.Changed -= InvalidateTransform;
        Transition.TargetChanging -= PrepareConfiguration;
        Transition.PhaseChanged -= PhaseChanged;
        Transition.AnimationsReconfiguring -= UpdateActiveEffects;
        Release(_opacityAnimation);
        Release(_veilAnimation);
        Release(_scaleAnimation);
        Release(_transformOriginAnimation);
        Release(_slideOffsetAnimation);
        Release(_sizeAnimation);
        Release(_alignmentOffsetAnimation);
        _configurationPreparation?.Dispose();
        _scopeRegistration.Dispose();
    }
}
