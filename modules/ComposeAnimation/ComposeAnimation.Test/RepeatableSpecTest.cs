using Avalonia.Animation.Easings;
using ComposeAnimation.Runtime;

namespace ComposeAnimation.Test;

public class RepeatableSpecTest
{
    private static readonly TimeSpan Duration = TimeSpan.FromMilliseconds(600);

    private static TargetBasedAnimation<double> Animate(
        IAnimationSpec<double> spec,
        double from = 0,
        double to = 1000)
        => new(spec, new DoubleConverter(), from, to);

    private static TweenSpec<double> Tween(int durationMillis)
        => new(TimeSpan.FromMilliseconds(durationMillis), easing: new LinearEasing());

    [Fact]
    public void RestartCyclesThroughIterations()
    {
        var animation = Animate(new RepeatableSpec<double>(5, Tween(600), RepeatMode.Restart));

        Assert.Equal(250, animation.GetValue(TimeSpan.FromMilliseconds(150)), 3.0);
        // The second iteration restarts from the initial value.
        Assert.Equal(250, animation.GetValue(TimeSpan.FromMilliseconds(750)), 3.0);
        Assert.Equal(1000, animation.GetValue(TimeSpan.FromMilliseconds(600 - 1)), 3.0);
    }

    [Fact]
    public void ReverseCyclesBackAndForth()
    {
        var animation = Animate(new RepeatableSpec<double>(5, Tween(600), RepeatMode.Reverse));

        Assert.Equal(250, animation.GetValue(TimeSpan.FromMilliseconds(150)), 3.0);
        // The second iteration plays backwards.
        Assert.Equal(750, animation.GetValue(TimeSpan.FromMilliseconds(750)), 3.0);
        Assert.Equal(250, animation.GetValue(TimeSpan.FromMilliseconds(1350)), 3.0);
    }

    [Fact]
    public void DurationIsIterationsTimesIterationDuration()
    {
        var spec = new RepeatableSpec<double>(5, Tween(600));
        var animation = Animate(spec);

        Assert.Equal(TimeSpan.FromMilliseconds(3000), animation.Duration);
        Assert.False(animation.IsInfinite);
    }

    [Fact]
    public void StartOffsetDelayAndFastForward()
    {
        var offset = (int)Duration.TotalMilliseconds / 2;

        var plain = Animate(new RepeatableSpec<double>(5, Tween(600)));
        var delayed = Animate(new RepeatableSpec<double>(5, Tween(600), initialStartOffset: new StartOffset(offset)));
        var fastForwarded = Animate(new RepeatableSpec<double>(5, Tween(600), initialStartOffset: new StartOffset(offset, StartOffsetType.FastForward)));

        Assert.Equal(plain.Duration + TimeSpan.FromMilliseconds(offset), delayed.Duration);
        Assert.Equal(plain.Duration - TimeSpan.FromMilliseconds(offset), fastForwarded.Duration);

        // The delay shifts the whole animation; during the delay the value is unchanged.
        for (var t = 0; t <= offset; t += 10)
            Assert.Equal(plain.GetValue(TimeSpan.Zero), delayed.GetValue(TimeSpan.FromMilliseconds(t)));

        // Fast forward starts the animation right away from the given play time.
        for (var t = 0; t < 3 * 600; t += 17)
        {
            Assert.Equal(
                plain.GetValue(TimeSpan.FromMilliseconds(t)),
                fastForwarded.GetValue(TimeSpan.FromMilliseconds(t - offset)),
                3);
            Assert.Equal(
                plain.GetValue(TimeSpan.FromMilliseconds(t)),
                delayed.GetValue(TimeSpan.FromMilliseconds(t + offset)),
                3);
        }
    }

    [Fact]
    public void InfiniteRepeatableNeverFinishes()
    {
        var animation = Animate(new InfiniteRepeatableSpec<double>(Tween(600)));

        Assert.True(animation.IsInfinite);
        Assert.Equal(TimeSpan.MaxValue, animation.Duration);
        // Values cycle; 750ms lands in the 2nd iteration.
        Assert.Equal(250, animation.GetValue(TimeSpan.FromMilliseconds(150)), 3.0);
        Assert.Equal(250, animation.GetValue(TimeSpan.FromMilliseconds(750)), 3.0);
    }

    [Theory]
    [InlineData(RepeatMode.Restart, 0)]
    [InlineData(RepeatMode.Reverse, 0)]
    [InlineData(RepeatMode.Restart, 25)]
    [InlineData(RepeatMode.Reverse, 100)]
    public void InfiniteRepeatsKeepTheirExactPhaseAtTheLastTick(RepeatMode mode, int fastForward)
    {
        var cycle = new ProbeSpec();
        var offset = new StartOffset(fastForward, StartOffsetType.FastForward);
        IVectorizedAnimationSpec spec = new VectorizedInfiniteRepeatableSpec(cycle, mode, offset);
        // Shift back a whole number of pairs, staying beyond the first iteration.
        var pair = (cycle.Delay + cycle.Duration).Ticks * 2;
        var equivalent = TimeSpan.FromTicks(pair + TimeSpan.MaxValue.Ticks % pair);
        var expected = new double[2];
        var actual = new double[2];
        spec.GetVelocity(equivalent, [0, 1], [20, 30], [6, 7], expected);
        spec.GetEndVelocity([0, 1], [20, 30], [6, 7], actual);
        Assert.Equal(expected, actual);
        spec.GetValue(equivalent, [0, 1], [20, 30], [6, 7], expected);
        spec.GetValue(TimeSpan.MaxValue, [0, 1], [20, 30], [6, 7], actual);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void FastForwardIsAppliedBeforeRepresentingAFiniteDuration()
    {
        var offset = new StartOffset(1, StartOffsetType.FastForward);
        var cycle = new TweenSpec<double>(duration: TimeSpan.FromTicks(long.MaxValue / 2 + 1));
        var animation = Animate(new RepeatableSpec<double>(2, cycle, initialStartOffset: offset));
        Assert.Equal(long.MaxValue - (TimeSpan.TicksPerMillisecond - 1), animation.Duration.Ticks);
        Assert.Throws<OverflowException>(() => Animate(new RepeatableSpec<double>(3, cycle)));
    }

    [Fact]
    public void InfiniteRepeatableRejectsZeroDuration()
    {
        Assert.Throws<ArgumentException>(
            () => new InfiniteRepeatableSpec<double>(new SnapSpec<double>()));
    }

    [Fact]
    public void FiniteSnapHasNoSecondIterationClock()
    {
        var spec = new VectorizedRepeatableSpec(2, new VectorizedSnapSpec(TimeSpan.Zero));
        var result = new double[1];
        spec.GetValue(TimeSpan.FromTicks(1), [1], [20], [7], result);
        Assert.Equal(20d, result[0]);
        spec.GetVelocity(TimeSpan.FromTicks(1), [1], [20], [7], result);
        Assert.Equal(7d, result[0]);
    }

    [Fact]
    public void RepeatableRejectsZeroIterations()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new RepeatableSpec<double>(0, Tween(600)));
    }

    // Probed against animation-core-desktop 1.13.0-alpha01. Only the finite spec
    // re-enters its own velocity calculation with (start, startVelocity, end).
    [Theory]
    [InlineData(RepeatMode.Restart, 10, 0, 10, 10, 7, 7)]
    [InlineData(RepeatMode.Restart, 10, 90, 0, 0, 7, 7)]
    [InlineData(RepeatMode.Reverse, 10, 90, 100, 100, 7, 7)]
    [InlineData(RepeatMode.Reverse, 10, 91, 99, 99, 130, 97)]
    [InlineData(RepeatMode.Restart, 10, 190, 100, 0, 30, 97)]
    [InlineData(RepeatMode.Reverse, 10, 190, 0, 0, 130, 97)]
    [InlineData(RepeatMode.Restart, -10, 5, 0, 0, 7, 7)]
    [InlineData(RepeatMode.Restart, -10, 111, 1, 1, 30, 117)]
    [InlineData(RepeatMode.Reverse, -10, 111, 99, 99, 130, 117)]
    [InlineData(RepeatMode.Restart, 0, 101, 1, 1, 30, 107)]
    public void RepeatedVectorsKeepTheirClockAndVelocityAtIterationBoundaries(
        RepeatMode mode, int offsetMs, int playMs, double finiteMs, double infiniteMs,
        double finiteVelocity, double infiniteVelocity)
    {
        var offset = new StartOffset(Math.Abs(offsetMs), offsetMs < 0 ? StartOffsetType.Delay : StartOffsetType.FastForward);
        var cycle = new ProbeSpec();
        Check(new VectorizedRepeatableSpec(2, cycle, mode, offset), finiteMs, finiteVelocity);
        Check(new VectorizedInfiniteRepeatableSpec(cycle, mode, offset), infiniteMs, infiniteVelocity);

        void Check(IVectorizedAnimationSpec spec, double expectedMs, double startVelocity)
        {
            var time = TimeSpan.FromMilliseconds(playMs);
            var result = new double[2];
            cycle.VelocityTargets.Clear();
            spec.GetValue(time, [0, 1], [20, 30], [6, 7], result);
            Assert.Equal([expectedMs, startVelocity], result);
            spec.GetVelocity(time, [0, 1], [20, 30], [6, 7], result);
            Assert.Equal([-expectedMs, startVelocity + expectedMs], result);
            if (playMs + offsetMs <= 100)
                Assert.Equal([30d], cycle.VelocityTargets);
            else
            {
                var boundaryTarget = spec.IsInfinite ? 30d : 7d;
                Assert.Equal([boundaryTarget, boundaryTarget, 30d], cycle.VelocityTargets);
            }
        }
    }

    // Expose the child clock and the velocity it receives. A linear tween ignores initial velocity.
    private sealed class ProbeSpec : IVectorizedDurationBasedAnimationSpec
    {
        public List<double> VelocityTargets { get; } = [];
        public TimeSpan Delay => TimeSpan.FromMilliseconds(20);
        public TimeSpan Duration => TimeSpan.FromMilliseconds(80);

        public void GetValue(TimeSpan playTime, ReadOnlySpan<double> initial, ReadOnlySpan<double> target,
            ReadOnlySpan<double> initialVelocity, Span<double> destination)
        {
            destination[0] = playTime.TotalMilliseconds;
            destination[1] = initialVelocity[1];
        }

        public void GetVelocity(TimeSpan playTime, ReadOnlySpan<double> initial, ReadOnlySpan<double> target,
            ReadOnlySpan<double> initialVelocity, Span<double> destination)
        {
            VelocityTargets.Add(target[1]);
            destination[0] = -playTime.TotalMilliseconds;
            destination[1] = initialVelocity[1] + playTime.TotalMilliseconds;
        }
    }
}
