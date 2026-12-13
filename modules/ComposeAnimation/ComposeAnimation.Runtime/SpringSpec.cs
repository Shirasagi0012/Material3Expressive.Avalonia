using System.Diagnostics.CodeAnalysis;

namespace ComposeAnimation.Runtime;

/// <summary>
/// A spring animation spec that uses the given spring constants (i.e. damping ratio and
/// stiffness). The optional visibility threshold defines when the animation should be considered
/// visually close enough to round off to its target.
/// </summary>
public class SpringSpec<T> : IFiniteAnimationSpec<T>
{
    private readonly bool _hasVisibilityThreshold;

    public SpringSpec(
        double dampingRatio = Spring.DampingRatioNoBouncy,
        double stiffness = Spring.StiffnessMedium,
        T? visibilityThreshold = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(dampingRatio);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(stiffness);

        DampingRatio = dampingRatio;
        Stiffness = stiffness;
        VisibilityThreshold = visibilityThreshold;
        _hasVisibilityThreshold = !EqualityComparer<T>.Default.Equals(visibilityThreshold, default);
    }

    public double DampingRatio { get; set; }
    public double Stiffness { get; set; }
    public T? VisibilityThreshold { get; }

    /// <summary>Sample each vector component using Compose Float arithmetic and whole milliseconds
    /// even when the target property stores a Double. FloatConverter always uses this mode.</summary>
    public bool UseFloatPrecision { get; init; }

    // The built-in enter/exit defaults are declared before the host density is known.
    internal bool UseLayoutThreshold { get; init; }

    public IVectorizedFiniteAnimationSpec Vectorize(ITwoWayConverter<T> converter)
    {
        ArgumentNullException.ThrowIfNull(converter);

        double[]? threshold = null;
        var layout = UseLayoutThreshold && !_hasVisibilityThreshold && VisibilityThresholds.IsPixelLayout(converter);
        var value = layout ? VisibilityThresholds.For(converter) : VisibilityThreshold;
        if ((layout || _hasVisibilityThreshold) && value is { } visibilityThreshold)
        {
            threshold = new double[converter.Dimension];
            converter.To(visibilityThreshold, threshold);
        }

        return new VectorizedSpringSpec(DampingRatio, Stiffness, threshold.AsSpan(), converter.Dimension,
            singlePrecision: UseFloatPrecision || layout || converter is FloatConverter);
    }
}
