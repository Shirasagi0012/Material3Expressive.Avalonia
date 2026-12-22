using Avalonia.Animation.Easings;
using ComposeAnimation.Runtime;

namespace ComposeAnimation;

/// <summary>
/// Per-connection choreography passed to <see cref="Flight.Connect(FlightEndpoint, FlightEndpoint, FlightShuttle)"/>. Can be either a plain
/// per-frame callback (<see cref="Action{FlightFrame}"/>) or a setup-once shuttle created via
/// <see cref="Shuttles.Create"/>.
/// </summary>
public readonly struct FlightShuttle
{
    private readonly Action<FlightFrame>? _sample;
    private readonly Func<FlightContext, Action<FlightFrame>>? _setup;

    internal FlightShuttle(Action<FlightFrame> sample)
    {
        ArgumentNullException.ThrowIfNull(sample);
        _sample = sample;
        _setup = null;
    }

    internal FlightShuttle(Func<FlightContext, Action<FlightFrame>> setup)
    {
        ArgumentNullException.ThrowIfNull(setup);
        _sample = null;
        _setup = setup;
    }

    internal bool IsEmpty => _sample is null && _setup is null;

    internal Action<FlightFrame> Prepare(FlightContext context)
    {
        if (_sample is not null) return _sample;
        if (_setup is not null)
        {
            var sampler = _setup(context);
            return sampler ?? throw new InvalidOperationException("Shuttles.Create setup callback returned null.");
        }

        throw new InvalidOperationException("FlightShuttle is uninitialized.");
    }

    /// <summary>Creates a stateless shuttle from a per-frame sampling callback.</summary>
    public static implicit operator FlightShuttle(Action<FlightFrame> sample) => new(sample);
}

/// <summary>Factory and built-in shuttles for <see cref="Flight"/> connections.</summary>
public static class Shuttles
{
    /// <summary>
    /// Creates a shuttle whose <paramref name="setup"/> runs once during <see cref="Flight.PrepareAsync"/>
    /// to allocate temporary overlay controls, endpoint handles, or specs, and returns the per-frame sampler.
    /// </summary>
    public static FlightShuttle Create(Func<FlightContext, Action<FlightFrame>> setup)
        => new(setup);

    /// <summary>Hides B and moves A to B's bounds using a finite spec mapped to the flight timeline.</summary>
    public static FlightShuttle MoveA(IFiniteAnimationSpec<double> spec) => WithSpec(spec, SampleMoveA);

    /// <summary>Hides B and moves A to B's bounds using an optional local easing.</summary>
    public static FlightShuttle MoveA(IEasing? easing = null) => WithEasing(easing, SampleMoveA);

    /// <summary>Hides A and moves B from A's bounds to its own using a finite spec mapped to the flight timeline.</summary>
    public static FlightShuttle MoveB(IFiniteAnimationSpec<double> spec) => WithSpec(spec, SampleMoveB);

    /// <summary>Hides A and moves B from A's bounds to its own using an optional local easing.</summary>
    public static FlightShuttle MoveB(IEasing? easing = null) => WithEasing(easing, SampleMoveB);

    /// <summary>Moves and fades both layers using one finite spec. Placement can overshoot while opacity stays in [0, 1].</summary>
    public static FlightShuttle Crossfade(IFiniteAnimationSpec<double> spec) => WithSpec(spec, SampleCrossfade);

    /// <summary>Moves both layers and fades from A to B using the same optional local easing.</summary>
    public static FlightShuttle Crossfade(IEasing? easing = null) => WithEasing(easing, SampleCrossfade);

    private static FlightShuttle WithSpec(IFiniteAnimationSpec<double> spec, Action<FlightFrame, double> sample)
    {
        ArgumentNullException.ThrowIfNull(spec);
        return Create(_ =>
        {
            var curve = new TargetBasedAnimation<double>(spec, new DoubleConverter(), 0, 1);
            return f => sample(f, curve.GetValue(curve.Duration * f.Progress));
        });
    }

    private static FlightShuttle WithEasing(IEasing? easing, Action<FlightFrame, double> sample)
        => new((FlightFrame f) => sample(f, easing?.Ease(f.Progress) ?? f.Progress));

    private static void SampleMoveA(FlightFrame f, double t)
    {
        f.A.Place(Flight.Lerp(f.A.Bounds, f.B.Bounds, t));
        f.B.Opacity = 0;
    }

    private static void SampleMoveB(FlightFrame f, double t)
    {
        f.A.Opacity = 0;
        f.B.Place(Flight.Lerp(f.A.Bounds, f.B.Bounds, t));
    }

    private static void SampleCrossfade(FlightFrame f, double t)
    {
        var rect = Flight.Lerp(f.A.Bounds, f.B.Bounds, t);
        f.A.Place(rect);
        f.B.Place(rect);
        f.A.Opacity = 1 - t;
        f.B.Opacity = t;
    }
}
