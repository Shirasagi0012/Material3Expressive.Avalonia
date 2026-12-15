using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ComposeAnimation.Runtime;

public abstract class TransitionState<T> : ObservableObject
{
    private T _currentState;
    private T _targetState;
    private bool _isRunning;
    private int _updateDepth;
    private bool _changed;
    internal event Action? Changed;

    private protected TransitionState(T initialState)
    {
        _currentState = initialState;
        _targetState = initialState;
    }

    public T CurrentState
    {
        get => _currentState;
        internal set => SetProperty(ref _currentState, value);
    }

    public T TargetState
    {
        get => _targetState;
        internal set => SetProperty(ref _targetState, value);
    }

    internal bool IsRunning
    {
        get => _isRunning;
        set => SetProperty(ref _isRunning, value);
    }

    internal abstract void TransitionConfigured(Transition<T> transition);
    internal abstract void TransitionRemoved();

    protected void BeginUpdate() => _updateDepth++;

    protected void EndUpdate()
    {
        if (--_updateDepth == 0 && _changed)
        {
            _changed = false;
            Changed?.Invoke();
        }
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (_updateDepth > 0) _changed = true;
        else Changed?.Invoke();
    }
}

public sealed class MutableTransitionState<T>(T initialState) : TransitionState<T>(initialState)
{
    // C# cannot widen an overridden setter. Both properties use the base storage.
    public new T TargetState
    {
        get => base.TargetState;
        set => base.TargetState = value;
    }

    public bool IsIdle => EqualityComparer<T>.Default.Equals(CurrentState, TargetState) && !IsRunning;

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is nameof(CurrentState) or nameof(TargetState) or nameof(IsRunning))
            base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(IsIdle)));
    }

    internal override void TransitionConfigured(Transition<T> transition) { }
    internal override void TransitionRemoved() { }
}

public sealed class DeferredTransitionState<T>(T initialState) : TransitionState<T>(initialState)
{
    private T? _pendingTargetState;
    private bool _hasPendingTargetState;

    // Unconstrained T? is not Nullable<T> for value types; presence needs a separate flag.
    public T? PendingTargetState => _pendingTargetState;

    public bool HasPendingTargetState => _hasPendingTargetState;

    public void Defer(T targetState)
    {
        if (EqualityComparer<T>.Default.Equals(TargetState, targetState))
            SetPendingTarget(false, default);
        else
            SetPendingTarget(true, targetState);
    }

    public void AnimateTo(T targetState)
    {
        // A synchronous observer must see the whole update that Compose sees after recomposition.
        BeginUpdate();
        try
        {
            SetPendingTarget(false, default);
            TargetState = targetState;
        }
        finally { EndUpdate(); }
    }

    private void SetPendingTarget(bool hasValue, T? value)
    {
        var presenceChanged = _hasPendingTargetState != hasValue;
        var valueChanged = !EqualityComparer<T>.Default.Equals(_pendingTargetState, value);
        if (!presenceChanged && !valueChanged) return;

        _hasPendingTargetState = hasValue;
        _pendingTargetState = value;
        OnPropertyChanged(nameof(PendingTargetState));
        if (presenceChanged)
            OnPropertyChanged(nameof(HasPendingTargetState));
    }

    internal override void TransitionConfigured(Transition<T> transition) { }
    internal override void TransitionRemoved() { }
}

/// <summary>
/// A transition state whose progress can be controlled explicitly.  Seeking and animation are
/// serialized in the same way as Compose's <c>SeekableTransitionState</c>: a newer operation
/// cancels the operation currently waiting for frames, and the transition tree is sampled as one
/// unit on the clock that configured it.
/// </summary>
public sealed class SeekableTransitionState<T>(T initialState) : TransitionState<T>(initialState)
{
    private readonly MutatorMutex _mutatorMutex = new();
    private Transition<T>? _transition;
    private double _fraction;
    private SeekPlayback? _playback;
    private readonly List<SeekPlayback> _initialPlaybacks = [];
    private (CancellationToken Lifetime, PlayTimeAccumulator Clock)? _lastFrame;

    /// <summary>
    /// Progress from <see cref="TransitionState{T}.CurrentState"/> to <see cref="TransitionState{T}.TargetState"/>.
    /// A completed operation resets this value to zero, matching the transition's idle representation.
    /// </summary>
    public double Fraction
    {
        get => _fraction;
        internal set => SetProperty(ref _fraction, value);
    }

    /// <summary>Immediately places the whole transition at <paramref name="targetState"/>.</summary>
    public Task<bool> SnapToAsync(T targetState, CancellationToken cancellationToken = default)
    {
        var transition = _transition;
        if (transition is null) return Task.FromResult(true);
        transition.VerifyAccess();

        if (EqualityComparer<T>.Default.Equals(CurrentState, targetState) &&
            EqualityComparer<T>.Default.Equals(TargetState, targetState) && !transition.IsPreparing)
            return Task.FromResult(true);

        return _mutatorMutex.MutateAsync(
            token =>
            {
                if (token.IsCancellationRequested) return Task.FromResult(false);
                ClearPlaybacks(transition);
                transition.SetSeekableState(targetState, targetState, TimeSpan.Zero,
                    preserveCurrentValues: false);
                Fraction = 0;
                transition.FinishSeeking();
                return Task.FromResult(true);
            },
            MutatePriority.Default,
            cancellationToken, () => false);
    }

    public Task<bool> SeekToAsync(double fraction, CancellationToken cancellationToken = default)
        => SeekToAsync(TargetState, fraction, cancellationToken);

    /// <summary>
    /// Samples the transition at <paramref name="fraction"/>.  Unlike <see cref="SnapToAsync"/>,
    /// this leaves the transition in seeking mode so that subsequent calls can move freely in both
    /// directions without starting a normal frame loop.
    /// </summary>
    public Task<bool> SeekToAsync(T targetState, double fraction,
        CancellationToken cancellationToken = default)
    {
        ValidateFraction(fraction);
        var transition = _transition;
        if (transition is null) return Task.FromResult(true);
        transition.VerifyAccess();

        return _mutatorMutex.MutateAsync(
            token =>
            {
                if (token.IsCancellationRequested) return Task.FromResult(false);
                var hadInitialAnimations = ClearPlaybacks(transition);
                var oldTarget = TargetState;
                if (!EqualityComparer<T>.Default.Equals(targetState, oldTarget))
                {
                    // A target change starts a new segment at the former target, exactly as
                    // Compose does.  This also makes child transitions receive the new segment.
                    transition.SetSeekableState(oldTarget, targetState, TimeSpan.Zero);
                }
                else if (EqualityComparer<T>.Default.Equals(CurrentState, targetState))
                {
                    return Task.FromResult(true);
                }
                else
                {
                    transition.SetSeekingMode(true);
                    if (hadInitialAnimations) transition.RefreshAnimations();
                }

                Fraction = fraction;
                transition.SeekToPlayTime(SeekPlayback.ToPlayTime(transition.TotalDuration, fraction));
                return Task.FromResult(true);
            },
            MutatePriority.Default,
            cancellationToken, () => false);
    }

    public Task<bool> AnimateToAsync(FrameScope scope, IFiniteAnimationSpec<double>? animationSpec = null,
        CancellationToken cancellationToken = default)
        => AnimateToAsync(scope, TargetState, animationSpec, cancellationToken);

    /// <summary>Seeks the new segment while the previous segment advances its initial values on the supplied clock.</summary>
    public Task<bool> SeekToAsync(FrameScope scope, T targetState, double fraction, CancellationToken cancellationToken = default)
    {
        ValidateFraction(fraction);
        return RunScopedAsync(scope, targetState, fraction, null, cancellationToken);
    }

    /// <summary>
    /// Animates the progress to the end of the current segment.  The optional animation spec
    /// controls progress itself; the transition's child animations are sampled at the resulting
    /// fraction on every frame. Frames come from <paramref name="scope"/>. Like any run of the
    /// transition, the seek run takes the transition's run mutex, so it cancels a running
    /// <see cref="Transition.RunAsync"/> (and vice versa) instead of racing it.
    /// </summary>
    public Task<bool> AnimateToAsync(FrameScope scope, T targetState, IFiniteAnimationSpec<double>? animationSpec = null,
        CancellationToken cancellationToken = default)
        => RunScopedAsync(scope, targetState, null, animationSpec, cancellationToken);

    private Task<bool> RunScopedAsync(FrameScope scope, T targetState, double? seekFraction,
        IFiniteAnimationSpec<double>? animationSpec, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(scope);
        var transition = _transition;
        if (transition is null) return Task.FromResult(true);
        transition.VerifyAccess();
        scope.VerifyAccess();

        // Take the active run's last sample before the mutex cancels it. An explicit
        // stop or a change of frame scope starts a new clock on its first frame.
        var handoff = _lastFrame is { } frame && frame.Lifetime == scope.Lifetime ? frame.Clock : (PlayTimeAccumulator?)null;
        return scope.Track(() => transition.MutateWithRunMutexAsync(_mutatorMutex,
            (stateToken, runToken) => AnimateCoreAsync(scope, transition, targetState, seekFraction, animationSpec, handoff, stateToken, runToken),
            cancellationToken, () => false));
    }

    private async Task<bool> AnimateCoreAsync(FrameScope scope, Transition<T> transition, T targetState,
        double? seekFraction, IFiniteAnimationSpec<double>? animationSpec, PlayTimeAccumulator? handoff,
        CancellationToken stateToken, CancellationToken runToken)
    {
        // The run's one token: state mutex (caller token included), run mutex and scope lifetime.
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(stateToken, runToken, scope.Lifetime);
        var cancellationToken = linked.Token;
        if (cancellationToken.IsCancellationRequested) return false;

        transition.IsScopedSeek = true;
        var oldTarget = TargetState;
        var targetChanged = !EqualityComparer<T>.Default.Equals(targetState, oldTarget);
        if (targetChanged)
        {
            if (!EqualityComparer<T>.Default.Equals(CurrentState, oldTarget) && Fraction < 1 && transition.TotalDuration > TimeSpan.Zero)
            {
                var previous = _playback ?? new SeekPlayback(Fraction, transition.TotalDuration, null);
                previous.Duration = transition.TotalDuration;
                transition.SetInitialAnimations(previous);
                if (previous.HasChildren) _initialPlaybacks.Add(previous);
            }
            _playback = null;
            Fraction = 0;
            transition.SetSeekableState(oldTarget, targetState, TimeSpan.Zero);
        }
        else if (EqualityComparer<T>.Default.Equals(CurrentState, targetState))
        {
            return true;
        }
        else
        {
            transition.SetSeekingMode(true);
        }

        if (seekFraction.HasValue)
        {
            _playback = null;
            Fraction = seekFraction.Value;
            transition.SeekToPlayTime(SeekPlayback.ToPlayTime(transition.TotalDuration, Fraction));
            if (_initialPlaybacks.Count == 0) return true;
        }
        else if (_playback is null || !Equals(_playback.Spec, animationSpec))
            _playback = new(Fraction, transition.TotalDuration, animationSpec, _playback?.Velocity ?? 0);

        transition.SetSeekingMode(true);
        var running = false;
        // Transition.kt animateTo waits one frame for the new composition before
        // starting currentAnimation. Without a handed-off clock that frame is
        // already spent establishing the first timestamp in RunFrames.
        var composingTarget = targetChanged && handoff.HasValue && !seekFraction.HasValue;
        void Advance(TimeSpan delta, bool finish)
        {
            // Compose observes changes in totalDuration after the frame's initial-value updates.
            var durationAtFrameStart = transition.TotalDuration;
            foreach (var playback in _initialPlaybacks)
            {
                playback.Advance(delta, finish);
                playback.HasChildren = false;
            }
            if (_initialPlaybacks.Count != 0)
            {
                transition.Mutate(() => transition.UpdateInitialValues(_playback is null ? Fraction : null));
                _initialPlaybacks.RemoveAll(static p => !p.HasChildren);
            }
            if (composingTarget && !finish)
                composingTarget = false;
            else if (_playback is { } current)
            {
                current.Duration = durationAtFrameStart;
                current.Advance(delta, finish);
                Fraction = current.Fraction;
                if (Fraction == 1) _playback = null;
            }
            transition.SeekToPlayTime(SeekPlayback.ToPlayTime(transition.TotalDuration, Fraction));
        }

        try
        {
            if (MotionDurationScale.Combine(transition.DurationScale, scope.EffectiveDurationScale) <= 0 ||
                (_initialPlaybacks.Count == 0 && (Fraction == 1 || transition.TotalDuration <= TimeSpan.Zero)))
                Advance(default, true);
            else if (!await RunFrames()) return false;
        }
        finally
        {
            _lastFrame = null;
            if (running && !transition.IsDisposed) transition.SetRunningMode(false);
        }

        async Task<bool> RunFrames()
        {
            var clock = handoff.GetValueOrDefault();
            var initialized = handoff.HasValue;
            var reason = await scope.RunFramesAsync(frame =>
            {
                if (!initialized)
                {
                    initialized = true;
                    clock.AdvanceDelta(frame, 1);
                    _lastFrame = (scope.Lifetime, clock);
                    return true;
                }
                if (clock.IsBeforeLast(frame))
                    throw new ArgumentOutOfRangeException(nameof(frame),
                        "Animation frame time moved backwards.");

                // The transition's own scale times the scope's, read per frame (D21).
                var durationScale = MotionDurationScale.Combine(transition.DurationScale, scope.EffectiveDurationScale);
                var delta = clock.AdvanceDelta(frame, durationScale);
                _lastFrame = (scope.Lifetime, clock);
                Advance(delta, durationScale <= 0);
                if (!running)
                {
                    transition.SetRunningMode(true);
                    running = true;
                }
                return _initialPlaybacks.Count != 0 || _playback is not null;
            }, cancellationToken);
            return reason == AnimationEndReason.Finished;
        }

        if (seekFraction.HasValue) return true;
        _playback = null;
        Fraction = 1;
        transition.SeekToPlayTime(transition.TotalDuration);
        Fraction = 0;
        transition.FinishSeeking();
        return true;
    }

    private bool ClearPlaybacks(Transition<T> transition)
    {
        transition.IsScopedSeek = false;
        _playback = null;
        if (_initialPlaybacks.Count == 0) return false;
        _initialPlaybacks.Clear();
        transition.SetInitialAnimations(null);
        return true;
    }

    private static void ValidateFraction(double fraction)
    {
        if (!double.IsFinite(fraction) || fraction is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(fraction),
                "Fraction must be a finite value between 0 and 1.");
    }

    internal override void TransitionConfigured(Transition<T> transition)
    {
        if (_transition is not null && !ReferenceEquals(_transition, transition))
            throw new InvalidOperationException(
                "An instance of SeekableTransitionState cannot be used by different Transitions.");
        _transition = transition;
        transition.PropertyChanged += DurationChanged;
    }

    private void DurationChanged(object? sender, PropertyChangedEventArgs change)
    {
        // Transition.kt onTotalDurationChanged resamples a held fraction when layout
        // supplies a new timeline. Running playback takes the duration on its next frame.
        if (change.PropertyName != nameof(Transition<T>.TotalDuration) || _playback is not null ||
            _transition is not { IsScopedSeek: true, IsSeeking: true, IsDisposed: false } transition) return;
        var time = SeekPlayback.ToPlayTime(transition.TotalDuration, Fraction);
        if (time != transition.PlayTime) transition.SeekToPlayTime(time);
    }

    internal override void TransitionRemoved()
    {
        if (_transition is { } transition)
        {
            transition.PropertyChanged -= DurationChanged;
            ClearPlaybacks(transition);
        }
        _transition = null;
        _mutatorMutex.CancelCurrent();
    }
}

// The old and new segment share frame deltas, but each retains its own fraction, spec and duration.
internal sealed class SeekPlayback(double start, TimeSpan duration, IFiniteAnimationSpec<double>? spec, double velocity = 0)
{
    private readonly TargetBasedAnimation<double>? _animation = spec is null ? null : new(spec, new DoubleConverter(), start, 1, velocity);
    private readonly double _start = start;
    private TimeSpan _elapsed;
    internal IFiniteAnimationSpec<double>? Spec => spec;
    internal TimeSpan Duration { get; set; } = duration;
    internal double Fraction { get; private set; } = start;
    internal bool Finished { get; private set; }
    internal bool HasChildren { get; set; }
    internal TimeSpan PlayTime => ToPlayTime(Duration, Fraction);
    internal double Velocity => _animation?.GetVelocity(_elapsed) ??
        (_elapsed > TimeSpan.Zero && Duration > TimeSpan.Zero ? 1 / Duration.TotalSeconds : 0);

    internal static TimeSpan ToPlayTime(TimeSpan duration, double fraction)
    {
        if (duration <= TimeSpan.Zero || fraction <= 0) return TimeSpan.Zero;
        if (fraction >= 1) return duration;
        // Compose rounds to nanoseconds. A sample just before a whole millisecond must
        // stay on its near side when a FloatSpringSpec truncates the time to milliseconds.
        var nanos = Math.Round(duration.Ticks * 100d * fraction, MidpointRounding.AwayFromZero);
        var ticks = long.CreateSaturating(Math.Round(nanos / 100d, MidpointRounding.AwayFromZero));
        if ((ticks % TimeSpan.TicksPerMillisecond == 0 || ticks == duration.Ticks) && ticks * 100d > nanos)
            ticks--;
        return TimeSpan.FromTicks(Math.Min(ticks, duration.Ticks));
    }

    internal void Advance(TimeSpan delta, bool finish)
    {
        _elapsed = PlayTimeAccumulator.Add(_elapsed, delta);
        var remainingNanos = Math.Round(Duration.Ticks * 100d * (1d - _start), MidpointRounding.AwayFromZero);
        Finished = finish || (_animation?.IsFinished(_elapsed) ?? _elapsed.Ticks * 100d >= remainingNanos);
        if (Finished) Fraction = 1;
        else if (_animation is not null)
        {
            // SeekableTransitionState.recalculateAnimationValue treats NaN as the endpoint.
            var value = _animation.GetValue(_elapsed);
            if (double.IsNaN(value)) Finished = true;
            Fraction = Finished ? 1 : Math.Clamp(value, 0, 1);
        }
        else
        {
            var fraction = (float)(_elapsed.Ticks * 100d) / (float)remainingNanos;
            Fraction = (float)_start * (1f - fraction) + fraction;
        }
    }
}
