using CommunityToolkit.Mvvm.ComponentModel;

namespace ComposeAnimation.Runtime;

public interface IInfiniteTransitionAnimation
{
    string Label { get; }
    bool IsFinished { get; }
}

internal interface IInfiniteTransitionAnimationNode : IInfiniteTransitionAnimation
{
    void OnPlayTimeChanged(TimeSpan playTime);
    void SkipToEnd();
    void Reset();
    void Detach();
}

/// <summary>
/// Shared-timeline driver for infinitely repeating child animations, adapted from Compose
/// <c>InfiniteTransition</c>. Unlike <see cref="Transition"/>, children join the parent play time
/// (they stay in phase) and a <see cref="DurationScale"/> change restarts every child from its
/// initial value rather than scaling remaining time.
///
/// State only (D19): no clock, lifetime or scope field. <see cref="RunAsync"/> runs the loop in a
/// <see cref="FrameScope"/>; one loop at a time (D21), a newer run cancels the current one and
/// starts after its cleanup. When a run ends because its scope ended or a newer run took over,
/// play time is kept and the next run continues it; cancelling through the caller's token or
/// <see cref="Dispose"/> resets it as before. Threading: the constructing thread owns the object.
/// </summary>
public sealed class InfiniteTransition : ObservableObject, IDisposable
{
    private readonly List<IInfiniteTransitionAnimationNode> _animations = [];
    private readonly Queue<Action> _mutations = new();
    private readonly Queue<Action> _notifications = new();
    private readonly ThreadAffinity _owner = ThreadAffinity.Current;
    private readonly MutatorMutex _runMutex = new();
    private ClockAnimation? _activeLoop;
    private bool _processing;
    private bool _disposed;
    private bool _running;
    private bool _refreshChildNeeded;
    private TimeSpan _playTime;
    private TimeSpan _lastFrameTime = AnimationConstants.UnspecifiedTime;
    private PlaybackOrigin? _origin;
    private double _durationScale = 1;
    private double? _resumeScale;

    public InfiniteTransition(string? label = "InfiniteTransition")
    {
        Label = label;
        Animations = _animations.AsReadOnly();
    }

    public string? Label { get; }
    public bool IsRunning => _running;
    public TimeSpan PlayTime => _playTime;
    public IReadOnlyList<IInfiniteTransitionAnimation> Animations { get; }

    /// <summary>
    /// Wall-clock deltas are divided by this value to compute play time. Default is 1.
    /// Must be finite and &gt;= 0. Changing the scale restarts every child; 0 snaps each child to
    /// its target and suspends the frame loop until the scale is positive again.
    /// </summary>
    public double DurationScale
    {
        get => _durationScale;
        set
        {
            if (!double.IsFinite(value) || value < 0) throw new ArgumentOutOfRangeException(nameof(value));
            Mutate(() =>
            {
                if (_durationScale == value) return;
                _durationScale = value;
                Notify(nameof(DurationScale));
                WakeLoop();
            });
        }
    }

    private double EffectiveDurationScale(double scopeScale) => MotionDurationScale.Combine(_durationScale, scopeScale);

    private bool HasWork => _refreshChildNeeded || _animations.Any(a => !a.IsFinished);

    public TransitionAnimationState<TValue> AnimateValue<TValue>(
        TValue initialValue,
        TValue targetValue,
        ITwoWayConverter<TValue> typeConverter,
        InfiniteRepeatableSpec<TValue> animationSpec,
        string label = "ValueAnimation")
    {
        ArgumentNullException.ThrowIfNull(typeConverter);
        ArgumentNullException.ThrowIfNull(animationSpec);
        var animation = new TransitionAnimationState<TValue>(
            this, initialValue, targetValue, typeConverter, animationSpec, label);
        Mutate(() =>
        {
            if (animation.IsDetached) return;
            AddAnimation(animation);
        });
        return animation;
    }

    public Task<AnimationEndReason> RunAsync(FrameScope scope, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scope);
        VerifyAccess();
        scope.VerifyAccess();
        return scope.Track(() => _runMutex.MutateAsync(token => StartRun(scope, cancellationToken, token),
            MutatePriority.Default, cancellationToken, () => ClockAnimation.StopReason(scope.IsEnding, cancellationToken)));
    }

    private Task<AnimationEndReason> StartRun(FrameScope scope, CancellationToken caller, CancellationToken token)
    {
        ClockAnimation? driver = null;
        IDisposable? playback = null;
        driver = new ClockAnimation(scope, caller,
            (frame, active) =>
            {
                if (!_disposed) OnFrame(frame, scope.EffectiveDurationScale);
                if (HasWork && EffectiveDurationScale(scope.EffectiveDurationScale) != 0) active.RequestFrame();
            },
            reason =>
            {
                playback?.Dispose();
                if (ReferenceEquals(_activeLoop, driver)) _activeLoop = null;
                Execute(() =>
                {
                    _lastFrameTime = AnimationConstants.UnspecifiedTime;
                    // A handoff can itself be interrupted before its first frame.
                    _resumeScale = !caller.IsCancellationRequested && !_disposed &&
                        reason is AnimationEndReason.Interrupted or AnimationEndReason.ScopeEnded
                        ? _origin?.Scale ?? _resumeScale : null;
                    _origin = null;
                    if (_resumeScale is null) _playTime = TimeSpan.Zero;
                    SetRunning(false);
                    Notify(nameof(PlayTime));
                });
            }, mutationToken: token, infinite: true);
        _activeLoop = driver;
        playback = scope.RegisterPlaybackChanged(this, static animation => animation.WakeLoop());
        var zeroScale = EffectiveDurationScale(scope.EffectiveDurationScale) == 0;
        driver.Start(requestFrame: HasWork && !zeroScale,
            initialize: zeroScale ? () => Mutate(SkipToEndAll) : null);
        return driver.Completion;
    }

    private void WakeLoop() => _activeLoop?.RequestFrame();

    internal void OnFrame(TimeSpan frameTime) => OnFrame(frameTime, 1);

    private void OnFrame(TimeSpan frameTime, double scopeScale)
    {
        Mutate(() =>
        {
            if (_disposed) return;
            if (!AnimationConstants.IsUnspecified(_lastFrameTime) && frameTime < _lastFrameTime)
                throw new ArgumentOutOfRangeException(nameof(frameTime));
            _lastFrameTime = frameTime;
            var scale = EffectiveDurationScale(scopeScale);

            if (_origin?.Scale != scale)
            {
                var resume = _resumeScale == scale && scale > 0;
                _origin = new PlaybackOrigin(frameTime, resume ? _playTime : TimeSpan.Zero, scale);
                _resumeScale = null;
                if (!resume)
                    foreach (var animation in _animations) animation.Reset();
            }

            if (scale == 0)
            {
                SkipToEndAll();
                return;
            }

            _playTime = _origin.Value.At(frameTime, scale);
            Pulse(_playTime);
            Notify(nameof(PlayTime));
        });
    }

    private void Pulse(TimeSpan playTime)
    {
        _refreshChildNeeded = false;
        var allFinished = true;
        foreach (var animation in _animations)
        {
            if (!animation.IsFinished) animation.OnPlayTimeChanged(playTime);
            if (!animation.IsFinished) allFinished = false;
        }
        SetRunning(!allFinished);
    }

    private void SkipToEndAll()
    {
        _resumeScale = null;
        _origin = null;
        _refreshChildNeeded = false;
        foreach (var animation in _animations) animation.SkipToEnd();
        SetRunning(false);
    }

    private void SetRunning(bool value)
    {
        if (_running == value) return;
        _running = value;
        Notify(nameof(IsRunning));
    }

    private void AddAnimation(IInfiniteTransitionAnimationNode animation)
    {
        _animations.Add(animation);
        _refreshChildNeeded = true;
        WakeLoop();
    }

    internal void RemoveAnimation(IInfiniteTransitionAnimationNode animation)
    {
        _animations.Remove(animation);
        WakeLoop();
    }

    internal void AnimationChanged()
    {
        _refreshChildNeeded = true;
        WakeLoop();
    }

    internal void VerifyThreadAccess() => _owner.Verify(this);

    internal void VerifyAccess()
    {
        _owner.Verify(this);
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    internal void Mutate(Action action)
    {
        VerifyAccess();
        Execute(() => { if (!_disposed) action(); });
    }

    private void Execute(Action action)
    {
        _mutations.Enqueue(action);
        if (_processing) return;
        _processing = true;
        try
        {
            while (_mutations.Count > 0 || _notifications.Count > 0)
            {
                while (_mutations.TryDequeue(out var mutation)) mutation();
                while (_notifications.TryDequeue(out var notification)) notification();
            }
        }
        finally
        {
            _mutations.Clear();
            _notifications.Clear();
            _processing = false;
        }
    }

    internal void Publish(Action notification) => _notifications.Enqueue(notification);
    private void Notify(string name) => Publish(() => OnPropertyChanged(name));

    public void Dispose()
    {
        VerifyThreadAccess();
        if (_disposed) return;
        Execute(DisposeCore);
    }

    private void DisposeCore()
    {
        if (_disposed) return;
        _disposed = true;
        _runMutex.CancelCurrent();
        foreach (var animation in _animations) animation.Detach();
        _animations.Clear();
        SetRunning(false);
        _playTime = TimeSpan.Zero;
        _lastFrameTime = AnimationConstants.UnspecifiedTime;
        _origin = null;
        WakeLoop();
        Notify(nameof(PlayTime));
    }

    public sealed class TransitionAnimationState<TValue> : ObservableObject, IInfiniteTransitionAnimationNode, IAnimationValue<TValue>, IDisposable
    {
        private readonly InfiniteTransition _owner;
        private InfiniteRepeatableSpec<TValue> _animationSpec;
        private bool _detached;
        private bool _startOnTheNextFrame;
        private TimeSpan _playTimeOffset;

        internal TransitionAnimationState(
            InfiniteTransition owner,
            TValue initialValue,
            TValue targetValue,
            ITwoWayConverter<TValue> typeConverter,
            InfiniteRepeatableSpec<TValue> animationSpec,
            string label)
        {
            _owner = owner;
            TypeConverter = typeConverter;
            Label = label;
            InitialValue = initialValue;
            TargetValue = targetValue;
            _animationSpec = animationSpec;
            Value = initialValue;
            Animation = new TargetBasedAnimation<TValue>(animationSpec, typeConverter, initialValue, targetValue);
        }

        public ITwoWayConverter<TValue> TypeConverter { get; }
        public string Label { get; }
        public TValue Value { get; private set; }
        public TValue InitialValue { get; private set; }
        public TValue TargetValue { get; private set; }
        public IAnimationSpec<TValue> AnimationSpec => _animationSpec;
        public TargetBasedAnimation<TValue> Animation { get; private set; }
        public bool IsFinished { get; private set; }
        internal bool IsDetached => _detached;

        void IInfiniteTransitionAnimationNode.OnPlayTimeChanged(TimeSpan playTime) => OnPlayTimeChanged(playTime);

        private void OnPlayTimeChanged(TimeSpan playTime)
        {
            if (_detached) return;
            _owner._refreshChildNeeded = false;
            if (_startOnTheNextFrame)
            {
                _startOnTheNextFrame = false;
                _playTimeOffset = playTime;
            }

            var local = playTime - _playTimeOffset;
            var old = Value;
            var wasFinished = IsFinished;
            Value = Animation.GetValue(local);
            IsFinished = Animation.IsFinished(local);
            if (!EqualityComparer<TValue>.Default.Equals(old, Value)) Notify(nameof(Value));
            if (wasFinished != IsFinished) Notify(nameof(IsFinished));
        }

        void IInfiniteTransitionAnimationNode.SkipToEnd()
        {
            if (_detached) return;
            var old = Value;
            Value = Animation.TargetValue;
            _startOnTheNextFrame = true;
            if (!EqualityComparer<TValue>.Default.Equals(old, Value)) Notify(nameof(Value));
        }

        void IInfiniteTransitionAnimationNode.Reset() => _startOnTheNextFrame = true;

        public void Update(
            TValue initialValue,
            TValue targetValue,
            InfiniteRepeatableSpec<TValue>? animationSpec = null)
        {
            VerifyAttached();
            _owner.Mutate(() =>
            {
                if (_detached) return;
                var spec = animationSpec ?? _animationSpec;
                if (EqualityComparer<TValue>.Default.Equals(InitialValue, initialValue) &&
                    EqualityComparer<TValue>.Default.Equals(TargetValue, targetValue) &&
                    ReferenceEquals(_animationSpec, spec))
                    return;
                UpdateValues(initialValue, targetValue, spec);
            });
        }

        private void UpdateValues(
            TValue initialValue,
            TValue targetValue,
            InfiniteRepeatableSpec<TValue> animationSpec)
        {
            InitialValue = initialValue;
            TargetValue = targetValue;
            _animationSpec = animationSpec;
            Animation = new TargetBasedAnimation<TValue>(animationSpec, TypeConverter, initialValue, targetValue);
            IsFinished = false;
            _startOnTheNextFrame = true;
            _owner.AnimationChanged();
            Notify(nameof(InitialValue));
            Notify(nameof(TargetValue));
            Notify(nameof(AnimationSpec));
            Notify(nameof(Animation));
            Notify(nameof(IsFinished));
        }

        private void Notify(string name) => _owner.Publish(() =>
        {
            if (!_detached) OnPropertyChanged(name);
        });

        private void VerifyAttached()
        {
            _owner.VerifyAccess();
            ObjectDisposedException.ThrowIf(_detached, this);
        }

        public void Dispose()
        {
            _owner.VerifyThreadAccess();
            if (_detached) return;
            _owner.Mutate(() =>
            {
                _detached = true;
                _owner.RemoveAnimation(this);
            });
        }

        void IInfiniteTransitionAnimationNode.Detach() => _detached = true;
    }
}
