// DefaultFlingBehavior in AndroidX AbstractScrollableNode.kt. Apache-2.0.
using ComposeAnimation;
using ComposeAnimation.Runtime;

namespace Material3Expressive.Foundation.Input;

internal static class ScrollDecay
{
    // The fixed DefaultFlingBehavior uses MotionDurationScale(1). Raw frames
    // keep the physical duration independent from scaled visual transitions.
    internal static async Task<float> RunAsync(AnimationScope scope, float density, float velocity,
        Func<float, float> consume, CancellationToken token)
    {
        if (MathF.Abs(velocity) <= 1) return velocity;
        var decay = new DecayAnimation<float>(DecayAnimationSpec.SplineBasedDecay<float>(density),
            new FloatConverter(), 0, velocity);
        TimeSpan? started = null;
        var previous = 0f;
        var remaining = velocity;
        await scope.RunFramesAsync(time =>
        {
            started ??= time;
            var elapsed = time - started.Value;
            var value = decay.GetValue(elapsed);
            var delta = value - previous;
            var consumed = consume(delta);
            previous = value;
            remaining = decay.GetVelocity(elapsed);
            return MathF.Abs(delta - consumed) <= .5f && !decay.IsFinished(elapsed);
        }, token);
        return remaining;
    }
}
