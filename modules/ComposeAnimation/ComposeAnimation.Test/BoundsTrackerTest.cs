using Avalonia;
using Avalonia.Animation.Easings;
using ComposeAnimation.Runtime;

namespace ComposeAnimation.Test;

public class BoundsTrackerTest
{
    private static TweenSpec<Rect> Linear() =>
        new(TimeSpan.FromMilliseconds(200), easing: new LinearEasing());

    [Fact]
    public void CallerCanSeekBothWaysAndResetToAnUnrelatedPlacement()
    {
        var tracker = new BoundsTracker();
        var start = new Rect(5.25, -12.5, 20, 40);
        var target = new Rect(105.25, 47.5, 60, 80);
        var spec = Linear();

        void CheckSample(double fraction, Rect expected)
        {
            var actual = tracker.Approach(target, fraction, spec);
            Assert.Equal(expected.Left, actual.Left, 8);
            Assert.Equal(expected.Top, actual.Top, 8);
            Assert.Equal(expected.Right, actual.Right, 8);
            Assert.Equal(expected.Bottom, actual.Bottom, 8);
        }

        Assert.Equal(start, tracker.Approach(start, .5, spec));
        Assert.Equal(start, tracker.Approach(target, 0, spec));
        CheckSample(.75, new Rect(80.25, 32.5, 50, 70));
        Assert.Equal(target, tracker.Approach(target, 1, spec));
        CheckSample(.25, new Rect(30.25, 2.5, 30, 50));
        Assert.Equal(start, tracker.Approach(target, 0, spec));

        tracker.Reset();
        Assert.Equal(target, tracker.Approach(target, 0, spec));
    }

    [Fact]
    public void CoincidentEndpointsStillVisitAnExplicitKeyframeWhenSeekingInEitherDirection()
    {
        var tracker = new BoundsTracker();
        var home = new Rect(1.25, 2.5, 18.25, 12.75);
        var excursion = new Rect(41.25, 26.5, 26.25, 32.75);
        var path = new KeyframesSpecConfig<Rect> { Duration = TimeSpan.FromMilliseconds(200) };
        path.At(100, excursion);
        var spec = new KeyframesSpec<Rect>(path);

        Assert.Equal(excursion, tracker.Approach(home, .5, spec));
        Assert.Equal(home, tracker.Approach(home, 0, spec));
        Assert.Equal(new Rect(21.25, 14.5, 22.25, 22.75), tracker.Approach(home, .25, spec));
        Assert.Equal(home, tracker.Approach(home, 1, spec));
        Assert.Equal(new Rect(11.25, 8.5, 20.25, 17.75), tracker.Approach(home, .875, spec));
        Assert.Equal(excursion, tracker.Approach(home, .5, spec));

        tracker.Reset();
        var newHome = new Rect(9.25, -6.5, 10.25, 16.75);
        Assert.Equal(new Rect(25.25, 10, 18.25, 24.75), tracker.Approach(newHome, .25, spec));
        Assert.Equal(newHome, tracker.Approach(newHome, 0, spec));
        Assert.Equal(newHome, tracker.Approach(newHome, 1, spec));
    }

    [Fact]
    public void RetargetingOnlySizeOrPositionPreservesTheOtherTrajectory()
    {
        var tracker = new BoundsTracker();
        var spec = Linear();
        tracker.Approach(new Rect(0, 10, 20, 40), 1, spec);
        var halfway = tracker.Approach(new Rect(100, 70, 60, 80), .5, spec);
        Assert.Equal(new Rect(50, 40, 40, 60), halfway);

        var resized = new Rect(100, 70, 200, 120);
        Assert.Equal(new Rect(0, 10, 40, 60), tracker.Approach(resized, 0, spec));
        Assert.Equal(new Rect(50, 40, 120, 90), tracker.Approach(resized, .5, spec));

        var moved = new Rect(300, 210, 200, 120);
        Assert.Equal(new Rect(50, 40, 40, 60), tracker.Approach(moved, 0, spec));
        Assert.Equal(new Rect(175, 125, 120, 90), tracker.Approach(moved, .5, spec));
    }

    [Fact]
    public void ReplacingTheSpecCanChangeThePathWithoutChangingTheEndpoints()
    {
        var tracker = new BoundsTracker();
        var start = new Rect(0, 0, 24, 24);
        var end = new Rect(80, 40, 48, 48);
        var spec = Linear();

        tracker.Approach(start, 0, spec);
        var midpoint = tracker.Approach(end, .5, spec);
        Assert.Equal(new Rect(40, 20, 36, 36), midpoint);
        Assert.Equal(end, tracker.Approach(end, .5, new SnapSpec<Rect>()));
        Assert.Equal(midpoint, tracker.Approach(end, .5, spec));
    }

    [Fact]
    public void PixelEdgesRoundIndividuallyAndBecomeTheNextVisibleOrigin()
    {
        var tracker = new BoundsTracker();
        var start = new PixelRect(-2, 2, 3, 5);
        var target = new PixelRect(-1, 3, 4, 6);
        var spec = Linear();
        Assert.Equal(start, tracker.Approach(start, .7f, spec));

        // At half time the edges are -1.5, 2.5, 2 and 8. Rounding
        // width and height directly would make the rectangle a pixel larger.
        var halfway = tracker.Approach(target, .5, spec);
        Assert.Equal(new PixelRect(-1, 3, 3, 5), halfway);

        var redirected = new PixelRect(41, 51, 101, 121);
        Assert.Equal(halfway, tracker.Approach(redirected, 0f, spec));
        Assert.Equal(redirected, tracker.Approach(redirected, 1f, spec));
        Assert.Equal(halfway, tracker.Approach(redirected, 0f, spec));
    }

    [Fact]
    public void PixelFractionMatchesTheComposePaneHalfPixelBoundary()
    {
        var tracker = new BoundsTracker();
        var spec = Linear();
        tracker.Approach(new PixelRect(0, 0, 20, 30), 0f, spec);

        // 200 ms times 0.7f gives 140,000,000 ns in Compose. Widening the
        // fraction first loses one tick and places the edge at 3 instead of 4.
        var target = new PixelRect(5, 0, 20, 30);
        Assert.Equal(new PixelRect(4, 0, 20, 30), tracker.Approach(target, .7f, spec));
        Assert.Equal(new PixelRect(4, 0, 20, 30), tracker.Approach(target, .7, spec));
    }

    [Fact]
    public void PixelFractionIsValidatedBeforeRoundingToSinglePrecision()
    {
        var tracker = new BoundsTracker();
        var target = new PixelRect(0, 0, 20, 30);
        Assert.Throws<ArgumentOutOfRangeException>(() => tracker.Approach(target, Math.BitIncrement(1d)));
        Assert.Throws<ArgumentOutOfRangeException>(() => tracker.Approach(target, -double.Epsilon));
    }

    [Fact]
    public void APathThatCrossesItsOppositeEdgeCanBePlacedAndRetargeted()
    {
        var tracker = new BoundsTracker();
        var path = new KeyframesSpecConfig<Rect> { Duration = TimeSpan.FromMilliseconds(200) };
        path.At(100, new Rect(42, 10, -6, 8));
        var spec = new KeyframesSpec<Rect>(path);
        tracker.Approach(new Rect(0, 0, 100, 80), 0, spec);

        var halfway = tracker.Approach(new Rect(30, 20, 4, 6), .5, spec);
        Assert.Equal(new Rect(42, 10, 0, 8), halfway);
        Assert.Equal(halfway, tracker.Approach(new Rect(0, 0, 90, 90), 0, spec));
    }

    private sealed class CallbackEasing(Func<double, double> evaluate) : Easing
    {
        public override double Ease(double progress) => evaluate(progress);
    }

    public enum SpecFault
    {
        Vectorization,
        Duration,
        Sampling,
        NaN,
        PositiveInfinity,
        NegativeInfinity
    }

    public static TheoryData<SpecFault> SpecFaults => new()
    {
        SpecFault.Vectorization,
        SpecFault.Duration,
        SpecFault.Sampling,
        SpecFault.NaN,
        SpecFault.PositiveInfinity,
        SpecFault.NegativeInfinity
    };

    private static IFiniteAnimationSpec<Rect> FaultySpec(SpecFault fault)
    {
        if (fault is SpecFault.Vectorization or SpecFault.Duration)
        {
            return new ReentrantTween<Rect>(() => throw new InvalidOperationException("Setup failed"),
                duringDuration: fault == SpecFault.Duration);
        }

        var easing = new CallbackEasing(_ => fault switch
        {
            SpecFault.NaN => double.NaN,
            SpecFault.PositiveInfinity => double.PositiveInfinity,
            SpecFault.NegativeInfinity => double.NegativeInfinity,
            _ => throw new InvalidOperationException("Sampling failed")
        });
        return new TweenSpec<Rect>(TimeSpan.FromMilliseconds(200), easing: easing);
    }

    [Theory]
    [MemberData(nameof(SpecFaults))]
    public void FirstRejectedSampleCannotBecomeTheOrigin(SpecFault fault)
    {
        var tracker = new BoundsTracker();
        var first = new Rect(12, 18, 20, 24);
        Assert.Throws<InvalidOperationException>(() =>
            tracker.Approach(new Rect(52, 92, 44, 48), .5, FaultySpec(fault)));
        Assert.Equal(first, tracker.Approach(first, 0, Linear()));
    }

    [Theory]
    [MemberData(nameof(SpecFaults))]
    public void FailedRetargetPreservesTheFullSeekablePath(SpecFault fault)
    {
        var tracker = new BoundsTracker();
        var start = new Rect(12, 18, 20, 24);
        var destination = new Rect(112, 118, 120, 124);
        var spec = Linear();
        tracker.Approach(start, 0, spec);
        Assert.Equal(new Rect(62, 68, 70, 74), tracker.Approach(destination, .5, spec));

        Assert.Throws<InvalidOperationException>(() =>
            tracker.Approach(new Rect(52, 92, 44, 48), .5, FaultySpec(fault)));

        Assert.Equal(new Rect(37, 43, 45, 49), tracker.Approach(destination, .25, spec));
        Assert.Equal(start, tracker.Approach(destination, 0, spec));
        Assert.Equal(destination, tracker.Approach(destination, 1, spec));
    }

    [Fact]
    public void InvalidPixelSampleNeitherSeedsNorRedirectsTheTrajectory()
    {
        var tracker = new BoundsTracker();
        var start = new PixelRect(12, 18, 20, 24);
        var target = new PixelRect(113, 119, 121, 125);
        var rejected = new PixelRect(52, 92, 44, 48);
        var bad = FaultySpec(SpecFault.NaN);
        var spec = Linear();

        Assert.Throws<InvalidOperationException>(() => tracker.Approach(rejected, .5, bad));
        Assert.Equal(start, tracker.Approach(start, 0, spec));
        var midpoint = tracker.Approach(target, .5, spec);
        Assert.Throws<InvalidOperationException>(() => tracker.Approach(rejected, .5, bad));
        Assert.Equal(start, tracker.Approach(target, 0, spec));
        Assert.Equal(midpoint, tracker.Approach(target, .5, spec));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ResetFromAnEasingCallbackRetiresTheInterruptedRequest(bool reseedDuringReset)
    {
        var tracker = new BoundsTracker();
        var seed = new Rect(12, 18, 20, 24);
        var next = new Rect(52, 92, 44, 48);
        var linear = Linear();
        tracker.Approach(new Rect(0, 0, 40, 40), 0, linear);
        var reset = false;
        var easing = new CallbackEasing(progress =>
        {
            if (!reset)
            {
                reset = true;
                tracker.Reset();
                if (reseedDuringReset)
                {
                    tracker.Approach(seed, 0, linear);
                }
            }
            return progress;
        });
        var interrupting = new TweenSpec<Rect>(TimeSpan.FromMilliseconds(200), easing: easing);

        tracker.Approach(new Rect(100, 120, 60, 80), .5, interrupting);

        Assert.True(reset);
        Assert.Equal(reseedDuringReset ? seed : next, tracker.Approach(next, 0, linear));
    }

    [Theory]
    [InlineData(-.1)]
    [InlineData(1.1)]
    [InlineData(double.NaN)]
    public void AnInvalidFractionCannotRedirectTheActiveTrajectory(double fraction)
    {
        var tracker = new BoundsTracker();
        var spec = Linear();
        var start = new Rect(0, 0, 100, 90);
        var target = new Rect(60, 20, 50, 40);
        tracker.Approach(start, 0, spec);
        tracker.Approach(target, .5, spec);

        Assert.Throws<ArgumentOutOfRangeException>(() => tracker.Approach(new Rect(1, 2, 3, 4), fraction, spec));
        Assert.Equal(start, tracker.Approach(target, 0, spec));
    }
}
