namespace Material3Expressive.Foundation.Motion;

/// <summary>
/// A physics-based animation specification: no duration, no easing curve.
/// </summary>
/// <param name="DampingRatio">
/// Below 1 the spring overshoots and settles back; at 1 it is critically damped and never
/// overshoots. Material's effects springs are all critically damped by design — bounce belongs to
/// spatial motion only.
/// </param>
/// <param name="Stiffness">How hard the spring pulls toward the target. Higher is faster.</param>
/// <param name="VisibilityThreshold">
/// How close to the target counts as arrived, in the animated value's own units.
/// </param>
public readonly record struct SpringSpec(
    double DampingRatio,
    double Stiffness,
    double VisibilityThreshold = SpringSpec.DefaultVisibilityThreshold
)
{
    public const double DefaultVisibilityThreshold = ComposeAnimation.Runtime.Spring.DefaultDisplacementThreshold;

    // A theme spec may drive Float, Color or layout properties. Validate once against
    // the Float domain of MotionScheme, retaining SpringSpec<T>'s default(T) convention.
    internal bool IsReady => ComposeAnimation.Runtime.Spring.IsValid(
        DampingRatio, Stiffness, VisibilityThreshold == 0 ? DefaultVisibilityThreshold : VisibilityThreshold,
        singlePrecision: true);

    /// <summary>True when the spring cannot overshoot its target.</summary>
    public bool IsCriticallyDamped => DampingRatio >= 1.0;

    /// <summary>Creates an execution spec for a scalar in this specification's units.</summary>
    public ComposeAnimation.Runtime.SpringSpec<double> ToAnimationSpec() =>
        ToAnimationSpec(useFloatPrecision: false);

    // Some Avalonia animation hosts expose only Double specs for Compose Float properties.
    internal ComposeAnimation.Runtime.SpringSpec<double> ToAnimationSpec(bool useFloatPrecision) =>
        new(DampingRatio, Stiffness, VisibilityThreshold) { UseFloatPrecision = useFloatPrecision };
}
