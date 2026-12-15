using Avalonia;

namespace ComposeAnimation.Runtime;

/// <summary>
/// Samples one rectangle on a caller-owned timeline. Position and size
/// retarget independently from the last displayed value. The tracker never
/// requests frames. Use one tracker per item and coordinate system.
/// </summary>
public sealed class BoundsTracker
{
    private static readonly RectConverter Converter = new();
    private static readonly SpringSpec<Rect> DefaultSpec = new(
        stiffness: Spring.StiffnessMediumLow, visibilityThreshold: VisibilityThresholds.Rect);

    private readonly record struct Trajectory(Rect Origin, Rect Target, Rect Displayed,
        IFiniteAnimationSpec<Rect> Spec, TargetBasedAnimation<Rect>? Animation);

    private Trajectory? _path;
    private long _revision;

    /// <summary>Samples a DIP destination at a fraction in [0,1]. The first destination supplies the initial origin.</summary>
    public Rect Approach(Rect target, double fraction, IFiniteAnimationSpec<Rect>? spec = null)
        => Sample(target, fraction, spec ?? DefaultSpec, pixels: false);

    /// <summary>
    /// Samples physical pixels. Compose's adaptive BoundsTracker samples time in
    /// float nanoseconds and rounds each edge before the next retarget.
    /// </summary>
    public PixelRect Approach(PixelRect target, double fraction, IFiniteAnimationSpec<Rect>? spec = null)
    {
        var bounds = new Rect(target.X, target.Y, target.Width, target.Height);
        var sample = Sample(bounds, fraction, spec ?? DefaultSpec, pixels: true);
        return new PixelRect((int)sample.X, (int)sample.Y, (int)sample.Width, (int)sample.Height);
    }

    /// <summary>Forgets the trajectory. The next destination supplies both position and size origins.</summary>
    public void Reset()
    {
        ++_revision;
        _path = null;
    }

    private Rect Sample(Rect target, double fraction, IFiniteAnimationSpec<Rect> spec, bool pixels)
    {
        LayoutBounds.CheckTarget(target);
        if (!(fraction >= 0 && fraction <= 1))
        {
            throw new ArgumentOutOfRangeException(nameof(fraction));
        }

        var revision = _revision;
        var origin = target;
        TargetBasedAnimation<Rect>? animation = null;
        if (_path is { } prior)
        {
            origin = new Rect(
                prior.Target.Position != target.Position ? prior.Displayed.Position : prior.Origin.Position,
                prior.Target.Size != target.Size ? prior.Displayed.Size : prior.Origin.Size);
            if (prior.Target == target && ReferenceEquals(prior.Spec, spec))
            {
                animation = prior.Animation;
            }
        }

        Rect displayed;
        if (fraction == 0)
        {
            displayed = origin;
        }
        else if (fraction == 1)
        {
            displayed = target;
        }
        else
        {
            // Explicit keyframes can leave and return to the same rectangle.
            animation ??= new TargetBasedAnimation<Rect>(spec, Converter, origin, target);
            var duration = animation.Duration.Ticks;
            var ticks = pixels
                ? (long)((float)(duration * 100d) * (float)fraction) / 100
                : (long)(duration * fraction);
            var sample = LayoutBounds.Display(animation.GetValue(TimeSpan.FromTicks(ticks)));
            displayed = pixels ? RoundEdges(sample) : sample;
        }

        // User code can fail or reset this item while constructing or sampling
        // a spec. Only a successful, still-current sample advances the path.
        if (revision == _revision)
        {
            ++_revision;
            _path = new Trajectory(origin, target, displayed, spec, animation);
        }
        return displayed;
    }

    private static Rect RoundEdges(Rect sample)
    {
        static int Edge(double value) => (int)MathF.Floor((float)value + .5f);

        var x = Edge(sample.Left);
        var y = Edge(sample.Top);
        return new Rect(x, y, Math.Max(0, Edge(sample.Right) - x), Math.Max(0, Edge(sample.Bottom) - y));
    }
}
