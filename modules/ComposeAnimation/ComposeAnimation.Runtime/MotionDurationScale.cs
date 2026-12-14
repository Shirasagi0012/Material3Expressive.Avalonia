namespace ComposeAnimation.Runtime;

/// <summary>
/// Initial duration scale read when an Avalonia root animation scope is created.
/// Existing scopes use their own live duration scale. A transition's
/// <see cref="Transition.DurationScale"/> multiplies the effective scope scale.
/// </summary>
public static class MotionDurationScale
{
    private static readonly AsyncLocal<double?> Current = new();

    /// <summary>
    /// Wall-clock deltas are divided by this value to compute play time. Default is 1.
    /// Must be finite and &gt;= 0. A value of 0 snaps finite animations to their end on the next frame.
    /// </summary>
    public static double ScaleFactor
    {
        get => Current.Value ?? 1;
        set
        {
            if (!double.IsFinite(value) || value < 0)
                throw new ArgumentOutOfRangeException(nameof(value));
            Current.Value = value;
        }
    }

    /// <summary>Restores the default scale of 1 for the current async context.</summary>
    public static void Reset() => Current.Value = null;
}