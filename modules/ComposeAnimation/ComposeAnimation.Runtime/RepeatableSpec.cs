namespace ComposeAnimation.Runtime;

public enum RepeatMode
{
    /// <summary>Restarts the animation from the start value to the end value.</summary>
    Restart,

    /// <summary>Reverses the last iteration as the animation repeats.</summary>
    Reverse,
}

public enum StartOffsetType
{
    /// <summary>Delays the start of the animation.</summary>
    Delay,

    /// <summary>Fast forwards the animation to a given play time and starts it immediately.</summary>
    FastForward,
}

/// <summary>
/// A start offset for <see cref="RepeatableSpec{T}"/> and <see cref="InfiniteRepeatableSpec{T}"/>.
/// The offset is applied once, before the first iteration, and is not repeated.
/// </summary>
public readonly struct StartOffset
{
    /// <summary>The signed offset in milliseconds; negative for <see cref="StartOffsetType.Delay"/>.</summary>
    internal int Value { get; }

    public StartOffset(int offsetMillis, StartOffsetType offsetType = StartOffsetType.Delay)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offsetMillis);
        Value = offsetMillis * (offsetType == StartOffsetType.Delay ? -1 : 1);
    }

    public int OffsetMillis => Math.Abs(Value);

    public StartOffsetType OffsetType => Value > 0 ? StartOffsetType.FastForward : StartOffsetType.Delay;
}

/// <summary>
/// Plays a <see cref="IDurationBasedAnimationSpec{T}"/> <see cref="Iterations"/> times.
/// </summary>
public sealed class RepeatableSpec<T> : IFiniteAnimationSpec<T>
{
    public RepeatableSpec(
        int iterations,
        IDurationBasedAnimationSpec<T> animation,
        RepeatMode repeatMode = RepeatMode.Restart,
        StartOffset initialStartOffset = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(iterations, 1);
        ArgumentNullException.ThrowIfNull(animation);

        Iterations = iterations;
        Animation = animation;
        RepeatMode = repeatMode;
        InitialStartOffset = initialStartOffset;
    }

    public int Iterations { get; }
    public IDurationBasedAnimationSpec<T> Animation { get; }
    public RepeatMode RepeatMode { get; }
    public StartOffset InitialStartOffset { get; }

    public IVectorizedFiniteAnimationSpec Vectorize(ITwoWayConverter<T> converter)
        => new VectorizedRepeatableSpec(Iterations, Animation.Vectorize(converter), RepeatMode, InitialStartOffset);
}

/// <summary>
/// Plays a <see cref="IDurationBasedAnimationSpec{T}"/> infinitely. The animation never finishes on its
/// own and must be stopped by an external action.
/// </summary>
public sealed class InfiniteRepeatableSpec<T> : IAnimationSpec<T>
{
    public InfiniteRepeatableSpec(
        IDurationBasedAnimationSpec<T> animation,
        RepeatMode repeatMode = RepeatMode.Restart,
        StartOffset initialStartOffset = default)
    {
        ArgumentNullException.ThrowIfNull(animation);
        if (animation.Duration == TimeSpan.Zero && animation.Delay == TimeSpan.Zero)
            throw new ArgumentException("Animation to be infinitely repeated cannot have a 0-duration.", nameof(animation));

        Animation = animation;
        RepeatMode = repeatMode;
        InitialStartOffset = initialStartOffset;
    }

    public IDurationBasedAnimationSpec<T> Animation { get; }
    public RepeatMode RepeatMode { get; }
    public StartOffset InitialStartOffset { get; }

    public IVectorizedAnimationSpec Vectorize(ITwoWayConverter<T> converter)
        => new VectorizedInfiniteRepeatableSpec(Animation.Vectorize(converter), RepeatMode, InitialStartOffset);
}

public sealed class VectorizedRepeatableSpec : IVectorizedFiniteAnimationSpec
{
    private readonly RepeatTimeline _timeline;

    public VectorizedRepeatableSpec(
        int iterations,
        IVectorizedDurationBasedAnimationSpec animation,
        RepeatMode repeatMode = RepeatMode.Restart,
        StartOffset initialStartOffset = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(iterations, 1);
        ArgumentNullException.ThrowIfNull(animation);

        _timeline = new RepeatTimeline(animation, repeatMode, initialStartOffset, iterations);
    }

    public TimeSpan GetDuration(
        ReadOnlySpan<double> initial,
        ReadOnlySpan<double> target,
        ReadOnlySpan<double> initialVelocity)
        => _timeline.Duration;

    public void GetValue(
        TimeSpan playTime,
        ReadOnlySpan<double> initial,
        ReadOnlySpan<double> target,
        ReadOnlySpan<double> initialVelocity,
        Span<double> destination
    )
        => _timeline.Sample(playTime, initial, target, initialVelocity, destination, velocity: false);

    public void GetVelocity(
        TimeSpan playTime,
        ReadOnlySpan<double> initial,
        ReadOnlySpan<double> target,
        ReadOnlySpan<double> initialVelocity,
        Span<double> destination
    )
        => _timeline.Sample(playTime, initial, target, initialVelocity, destination, velocity: true);
}

public sealed class VectorizedInfiniteRepeatableSpec : IVectorizedAnimationSpec
{
    private readonly RepeatTimeline _timeline;

    public VectorizedInfiniteRepeatableSpec(
        IVectorizedDurationBasedAnimationSpec animation,
        RepeatMode repeatMode = RepeatMode.Restart,
        StartOffset initialStartOffset = default)
    {
        ArgumentNullException.ThrowIfNull(animation);

        _timeline = new RepeatTimeline(animation, repeatMode, initialStartOffset);
    }

    public bool IsInfinite => true;

    public TimeSpan GetDuration(
        ReadOnlySpan<double> initial,
        ReadOnlySpan<double> target,
        ReadOnlySpan<double> initialVelocity)
        => _timeline.Duration;

    public void GetValue(
        TimeSpan playTime,
        ReadOnlySpan<double> initial,
        ReadOnlySpan<double> target,
        ReadOnlySpan<double> initialVelocity,
        Span<double> destination
    )
        => _timeline.Sample(playTime, initial, target, initialVelocity, destination, velocity: false);

    public void GetVelocity(
        TimeSpan playTime,
        ReadOnlySpan<double> initial,
        ReadOnlySpan<double> target,
        ReadOnlySpan<double> initialVelocity,
        Span<double> destination
    )
        => _timeline.Sample(playTime, initial, target, initialVelocity, destination, velocity: true);
}

// AndroidX VectorizedAnimationSpec.kt. Both forms use the same local clock.
// Only a finite animation caps the repetition number at its last iteration.
internal readonly struct RepeatTimeline(
    IVectorizedDurationBasedAnimationSpec animation,
    RepeatMode mode,
    StartOffset offset,
    int? iterations = null)
{
    // Sample the child's phase in integer ticks. Offsetting TimeSpan.MaxValue
    // (the infinite end-velocity query) and multiplying by an iteration count
    // can both exceed Int64 even when the final TimeSpan is representable.
    private readonly long _offsetTicks = offset.Value * TimeSpan.TicksPerMillisecond;
    private Int128 IterationTicks => (Int128)animation.Delay.Ticks + animation.Duration.Ticks;

    internal TimeSpan Duration => iterations is int count
        ? TimeSpan.FromTicks(checked((long)(IterationTicks * count - _offsetTicks)))
        : TimeSpan.MaxValue;

    internal void Sample(
        TimeSpan playTime,
        ReadOnlySpan<double> initial,
        ReadOnlySpan<double> target,
        ReadOnlySpan<double> initialVelocity,
        Span<double> destination,
        bool velocity)
    {
        VectorValidation.Validate(initial, target, initialVelocity, destination.Length);
        Span<double> startVelocity = stackalloc double[initial.Length];
        var elapsed = (Int128)playTime.Ticks + _offsetTicks;
        var period = IterationTicks;
        var localTime = RepetitionPlayTime(elapsed, period);
        var effectiveVelocity = GetEffectiveInitialVelocity(elapsed, period, initial, target, initialVelocity, startVelocity);
        if (velocity)
            animation.GetVelocity(localTime, initial, target, effectiveVelocity, destination);
        else
            animation.GetValue(localTime, initial, target, effectiveVelocity, destination);
    }

    private TimeSpan RepetitionPlayTime(Int128 elapsed, Int128 period)
    {
        if (elapsed <= 0 || period == 0)
            return TimeSpan.Zero;

        var repeats = elapsed / period;
        if (iterations is int count)
            repeats = Int128.Min(repeats, count - 1);
        var local = elapsed - period * repeats;
        if (mode == RepeatMode.Reverse && repeats % 2 != 0)
            local = period - local;
        return TimeSpan.FromTicks(long.CreateSaturating(local));
    }

    private ReadOnlySpan<double> GetEffectiveInitialVelocity(
        Int128 elapsed, Int128 period,
        ReadOnlySpan<double> initial,
        ReadOnlySpan<double> target,
        ReadOnlySpan<double> initialVelocity,
        Span<double> startVelocity)
    {
        if (period == 0 || elapsed <= period)
            return initialVelocity;

        if (iterations is null)
            animation.GetVelocity(TimeSpan.FromTicks(long.CreateSaturating(period - _offsetTicks)),
                initial, target, initialVelocity, startVelocity);
        else
            // VectorizedRepeatableSpec re-enters at the first end. Its offset has
            // already been applied, so the elapsed time is exactly one period.
            animation.GetVelocity(RepetitionPlayTime(period, period), initial, initialVelocity, target, startVelocity);
        return startVelocity;
    }
}
