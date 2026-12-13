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
    private readonly TimeSpan _initialOffset = TimeSpan.FromMilliseconds(offset.Value);
    private TimeSpan IterationDuration => animation.Delay + animation.Duration;

    internal TimeSpan Duration => iterations is int count
        ? IterationDuration * count - _initialOffset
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
        var localTime = RepetitionPlayTime(playTime);
        var effectiveVelocity = GetEffectiveInitialVelocity(playTime, initial, target, initialVelocity, startVelocity);
        if (velocity)
            animation.GetVelocity(localTime, initial, target, effectiveVelocity, destination);
        else
            animation.GetValue(localTime, initial, target, effectiveVelocity, destination);
    }

    private TimeSpan RepetitionPlayTime(TimeSpan playTime)
    {
        var postOffset = playTime + _initialOffset;
        if (postOffset <= TimeSpan.Zero || IterationDuration == TimeSpan.Zero)
            return TimeSpan.Zero;

        var repeats = postOffset.Ticks / IterationDuration.Ticks;
        if (iterations is int count)
            repeats = Math.Min(repeats, count - 1L);
        return mode == RepeatMode.Restart || repeats % 2 == 0
            ? postOffset - IterationDuration * repeats
            : IterationDuration * (repeats + 1) - postOffset;
    }

    private ReadOnlySpan<double> GetEffectiveInitialVelocity(
        TimeSpan playTime,
        ReadOnlySpan<double> initial,
        ReadOnlySpan<double> target,
        ReadOnlySpan<double> initialVelocity,
        Span<double> startVelocity)
    {
        if (IterationDuration == TimeSpan.Zero || playTime + _initialOffset <= IterationDuration)
            return initialVelocity;

        var firstEnd = IterationDuration - _initialOffset;
        if (iterations is null)
            animation.GetVelocity(firstEnd, initial, target, initialVelocity, startVelocity);
        else
            // VectorizedRepeatableSpec re-enters getVelocityFromNanos(firstEnd, start,
            // startVelocity, end). At exactly firstEnd the strict guard above terminates
            // recursion. Preserve both the mapped clock and the upstream argument order.
            animation.GetVelocity(RepetitionPlayTime(firstEnd), initial, initialVelocity, target, startVelocity);
        return startVelocity;
    }
}
