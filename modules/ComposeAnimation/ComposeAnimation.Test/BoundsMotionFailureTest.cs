using Avalonia;
using Avalonia.Controls;

namespace ComposeAnimation.Test;

public class BoundsMotionFailureTest
{
    [Fact]
    public Task ResetFromAnInvalidationRetiresTheCurrentRequestImmediately() => OnUi(() =>
    {
        var owner = new Border();
        using var scene = new BoundsMotionFixture(owner);
        var calls = 0;
        BoundsMotion motion = null!;
        motion = new BoundsMotion(owner, () =>
        {
            calls++;
            motion.Reset();
        });
        using (motion)
        {
            motion.Approach(new Rect(0, 0, 20, 20));
            motion.Approach(new Rect(100, 0, 20, 20), BoundsMotionFixture.Linear());
            scene.Step(16);
            scene.Step(100);
            Assert.Null(motion.Value);
            Assert.False(motion.IsRunning);
            scene.AssertIdle();
            scene.Step(300);
            Assert.Equal(1, calls);
        }
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task AThrowingInvalidationEndsOnlyThatRequestAndReportsOnce(bool atCompletion) => OnUi(() =>
    {
        using var frames = new ManualFrameSource();
        var owner = new Border();
        var window = new AnimationTestWindow(frames) { Content = owner };
        var errors = new List<Exception>();
        window.AnimationRoot.AnimationFailed += (_, e) => errors.Add(e.Exception);
        var error = new InvalidOperationException("Invalidation failed");
        var start = new Rect(0, 0, 20, 20);
        var end = new Rect(100, 0, 20, 20);
        var spec = BoundsMotionFixture.Linear();
        var failures = 0;
        var recovered = false;
        BoundsMotion motion = null!;
        motion = new BoundsMotion(owner, () =>
        {
            if (recovered)
            {
                return;
            }
            var trigger = atCompletion ? !motion.IsRunning : motion.Value?.X is > 0 and < 100;
            if (trigger || failures > 0)
            {
                failures++;
                throw error;
            }
        });

        try
        {
            window.Show();
            motion.Approach(start, spec);
            motion.Approach(end, spec);
            frames.Pump(TimeSpan.FromMilliseconds(16));
            frames.Pump(TimeSpan.FromMilliseconds(atCompletion ? 200 : 100));
            Assert.False(motion.IsRunning);
            Assert.Equal(0, frames.PendingFrameCount);
            Assert.Same(error, Assert.Single(errors));
            frames.Pump(TimeSpan.FromMilliseconds(300));
            Assert.Equal(1, failures);

            recovered = true;
            motion.SnapTo(start);
            motion.Approach(end, spec);
            frames.Pump(TimeSpan.FromMilliseconds(16));
            frames.Pump(TimeSpan.FromMilliseconds(100));
            Assert.Equal(50, motion.Value!.Value.X);
            frames.Pump(TimeSpan.FromMilliseconds(100));
            Assert.Equal(end, motion.Value);
            Assert.False(motion.IsRunning);
            Assert.Equal(0, frames.PendingFrameCount);
            Assert.Single(errors);
        }
        finally
        {
            motion.Dispose();
            window.Close();
        }
    });
}
