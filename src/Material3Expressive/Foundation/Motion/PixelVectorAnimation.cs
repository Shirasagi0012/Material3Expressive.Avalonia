using ComposeAnimation.Runtime;

namespace Material3Expressive.Foundation.Motion;

// Compose IntOffset / IntSize project a sampled physical vector to integral pixels.
internal sealed class PixelVectorAnimation(IFiniteAnimationSpec<float> source, double scale) : IVectorizedFiniteAnimationSpec
{
    private readonly IVectorizedFiniteAnimationSpec _spec = source.Vectorize(new FloatConverter());
    public TimeSpan GetDuration(ReadOnlySpan<double> initial, ReadOnlySpan<double> target, ReadOnlySpan<double> velocity)
    {
        var duration = TimeSpan.Zero;
        for (var i = 0; i < initial.Length; i++)
        {
            var next = _spec.GetDuration([initial[i] * scale], [target[i] * scale], [velocity[i] * scale]);
            if (next > duration) duration = next;
        }
        return duration;
    }
    public void GetValue(TimeSpan time, ReadOnlySpan<double> initial, ReadOnlySpan<double> target, ReadOnlySpan<double> velocity, Span<double> destination)
    {
        Span<double> value = stackalloc double[1];
        for (var i = 0; i < destination.Length; i++)
        {
            _spec.GetValue(time, [initial[i] * scale], [target[i] * scale], [velocity[i] * scale], value);
            destination[i] = MathUtils.RoundToInt((float)value[0]) / scale;
        }
    }
    public void GetVelocity(TimeSpan time, ReadOnlySpan<double> initial, ReadOnlySpan<double> target, ReadOnlySpan<double> velocity, Span<double> destination)
    {
        Span<double> value = stackalloc double[1];
        for (var i = 0; i < destination.Length; i++)
        {
            _spec.GetVelocity(time, [initial[i] * scale], [target[i] * scale], [velocity[i] * scale], value);
            destination[i] = value[0] / scale;
        }
    }
    public void GetEndVelocity(ReadOnlySpan<double> initial, ReadOnlySpan<double> target, ReadOnlySpan<double> velocity, Span<double> destination)
    {
        Span<double> value = stackalloc double[1];
        for (var i = 0; i < destination.Length; i++)
        {
            _spec.GetEndVelocity([initial[i] * scale], [target[i] * scale], [velocity[i] * scale], value);
            destination[i] = value[0] / scale;
        }
    }
}
