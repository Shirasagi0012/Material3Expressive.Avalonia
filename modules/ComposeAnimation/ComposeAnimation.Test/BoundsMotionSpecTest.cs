using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using ComposeAnimation.Runtime;

namespace ComposeAnimation.Test;

public class BoundsMotionSpecTest
{
    private static readonly Rect Start = new(0, 0, 20, 20);
    private static readonly Rect End = new(100, 0, 20, 20);
    private static readonly Rect Redirected = new(-100, 0, 20, 20);

    public enum Cancellation
    {
        Reset,
        Dispose,
        SnapTo
    }

    [Theory]
    [InlineData(Cancellation.Reset, false)]
    [InlineData(Cancellation.Reset, true)]
    [InlineData(Cancellation.Dispose, false)]
    [InlineData(Cancellation.Dispose, true)]
    [InlineData(Cancellation.SnapTo, false)]
    [InlineData(Cancellation.SnapTo, true)]
    public Task CancellationDuringSetupLeavesNoOrphanFrames(Cancellation action, bool duringDuration) => OnUi(() =>
    {
        var owner = new Border();
        using var scene = new BoundsMotionFixture(owner);
        var invalidated = false;
        using var motion = new BoundsMotion(owner, () => invalidated = true);
        motion.Approach(Start);
        motion.Approach(End, new ReentrantTween<Rect>(() =>
        {
            switch (action)
            {
                case Cancellation.Reset:
                    motion.Reset();
                    break;
                case Cancellation.Dispose:
                    motion.Dispose();
                    break;
                case Cancellation.SnapTo:
                    motion.SnapTo(Redirected);
                    break;
            }
        }, duringDuration));

        Rect? expected = action == Cancellation.SnapTo ? Redirected : null;
        Assert.Equal(expected, motion.Value);
        Assert.Equal(expected, motion.Target);
        Assert.False(motion.IsRunning);
        scene.AssertIdle();
        scene.Step(16);
        scene.Step(200);
        Assert.False(invalidated);
        Assert.Equal(expected, motion.Value);
    });

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public Task ANewRequestDuringSetupOnlySupersedesItsOwnMotion(bool redirect, bool duringDuration) => OnUi(() =>
    {
        var owner = new Border();
        using var scene = new BoundsMotionFixture(owner);
        using var motion = new BoundsMotion(owner);
        using var other = new BoundsMotion(owner);
        var nested = redirect ? motion : other;
        motion.Approach(Start);
        other.Approach(Start);
        motion.Approach(End, new ReentrantTween<Rect>(
            () => nested.Approach(Redirected, BoundsMotionFixture.Linear()), duringDuration));
        scene.Step(16);
        scene.Step(100);
        Assert.True(motion.IsRunning);
        Assert.Equal(redirect ? Redirected : End, motion.Target);
        Assert.Equal(redirect ? -50 : 50, motion.Value!.Value.X);
        Assert.Equal(-50, nested.Value!.Value.X);
        scene.Step(100);
        Assert.Equal(redirect ? Redirected : End, motion.Value);
        Assert.Equal(Redirected, nested.Value);
        Assert.False(motion.IsRunning);
        Assert.False(other.IsRunning);
        scene.AssertIdle();
    });

    private sealed class InvalidEasing(bool throws) : Easing
    {
        public override double Ease(double progress)
        {
            if (progress == 0)
            {
                return 0;
            }
            return throws ? throw new InvalidOperationException("Easing failed") : double.NaN;
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task SetupFailureIsReportedOnce(bool duringDuration) =>
        CheckFailure(new ReentrantTween<Rect>(() => throw new InvalidOperationException("Setup failed"), duringDuration));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task InvalidSamplesAreReportedOnce(bool throws) =>
        CheckFailure(new TweenSpec<Rect>(TimeSpan.FromMilliseconds(200), easing: new InvalidEasing(throws)));

    private static Task CheckFailure(IFiniteAnimationSpec<Rect> spec) => OnUi(() =>
    {
        var owner = new Border();
        using var scene = new BoundsMotionFixture(owner);
        using var motion = new BoundsMotion(owner);
        motion.Approach(Start);
        motion.Approach(End, spec);
        scene.Step(16);
        scene.Step(100);
        Assert.IsType<InvalidOperationException>(scene.TakeFailure());
        Assert.Equal(End, motion.Value);
        Assert.Equal(End, motion.Target);
        Assert.False(motion.IsRunning);
        Assert.Equal(End, motion.Approach(End, spec));
        scene.AssertIdle();

        motion.Approach(Start, BoundsMotionFixture.Linear());
        scene.Step(16);
        scene.Step(100);
        Assert.Equal(50, motion.Value!.Value.X);
        scene.Step(100);
        Assert.Equal(Start, motion.Value);
        scene.AssertIdle();
    });
}
