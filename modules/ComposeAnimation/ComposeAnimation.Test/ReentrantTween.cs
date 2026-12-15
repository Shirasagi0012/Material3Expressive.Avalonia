using Avalonia.Animation.Easings;
using ComposeAnimation.Runtime;

namespace ComposeAnimation.Test;

/// <summary>Runs user code once while the animation is being constructed.</summary>
internal sealed class ReentrantTween<T>(Action callback, bool duringDuration = false) : IFiniteAnimationSpec<T>
{
    public IVectorizedFiniteAnimationSpec Vectorize(ITwoWayConverter<T> converter)
    {
        var tween = new TweenSpec<T>(TimeSpan.FromMilliseconds(200), easing: new LinearEasing());
        if (duringDuration)
        {
            return new OnDuration(tween.Vectorize(converter), callback);
        }
        callback();
        return tween.Vectorize(converter);
    }

    private sealed class OnDuration(IVectorizedFiniteAnimationSpec inner, Action action)
        : IVectorizedFiniteAnimationSpec
    {
        private bool invoked;

        public TimeSpan GetDuration(ReadOnlySpan<double> initial, ReadOnlySpan<double> target,
            ReadOnlySpan<double> initialVelocity)
        {
            if (!invoked)
            {
                invoked = true;
                action();
            }
            return inner.GetDuration(initial, target, initialVelocity);
        }

        public void GetValue(TimeSpan playTime, ReadOnlySpan<double> initial, ReadOnlySpan<double> target,
            ReadOnlySpan<double> initialVelocity, Span<double> destination) =>
            inner.GetValue(playTime, initial, target, initialVelocity, destination);

        public void GetVelocity(TimeSpan playTime, ReadOnlySpan<double> initial, ReadOnlySpan<double> target,
            ReadOnlySpan<double> initialVelocity, Span<double> destination) =>
            inner.GetVelocity(playTime, initial, target, initialVelocity, destination);
    }
}
