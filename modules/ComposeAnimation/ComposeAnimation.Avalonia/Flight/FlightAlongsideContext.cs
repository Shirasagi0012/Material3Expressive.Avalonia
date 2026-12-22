using Avalonia;

namespace ComposeAnimation;

/// <summary>Setup for unpaired visuals animated by <see cref="Flight.Alongside"/>.</summary>
public sealed class FlightAlongsideContext
{
    private FlightPropertyScope? _scope;

    internal FlightAlongsideContext(FlightPropertyScope scope) => _scope = scope;

    /// <summary>
    /// Registers temporary opacity on a visual outside the connection layers.
    /// Each sample starts with the opacity observed during setup.
    /// </summary>
    public FlightOpacityHandle Opacity(Visual visual)
    {
        ArgumentNullException.ThrowIfNull(visual);
        return new FlightOpacityHandle(Scope.AcquireAlongsideOpacity(visual, this));
    }

    /// <summary>
    /// Registers a local transform with an optional transform origin. Flight excludes the
    /// transform when measuring resting geometry. Each sample starts at identity.
    /// </summary>
    public FlightTransformHandle RelativeTransform(Visual visual, RelativePoint? origin = null)
    {
        ArgumentNullException.ThrowIfNull(visual);
        return new FlightTransformHandle(Scope.AcquireRelativeTransform(visual, origin, this));
    }

    internal void Seal() => _scope = null;

    private FlightPropertyScope Scope => _scope ??
        throw new InvalidOperationException("Register handles only during Alongside setup.");
}

/// <summary>Temporary opacity for an unpaired visual in <see cref="Flight.Alongside"/>.</summary>
public readonly struct FlightOpacityHandle
{
    private readonly FlightPropertyScope.OpacitySlot _slot;

    internal FlightOpacityHandle(FlightPropertyScope.OpacitySlot slot) => _slot = slot;

    /// <summary>Opacity for the current frame, clamped to [0, 1].</summary>
    public double Value
    {
        get => _slot.Value;
        set => _slot.Value = value;
    }
}

/// <summary>Temporary local transform for an unpaired visual in <see cref="Flight.Alongside"/>.</summary>
public readonly struct FlightTransformHandle
{
    private readonly FlightPropertyScope.TransformSlot _slot;

    internal FlightTransformHandle(FlightPropertyScope.TransformSlot slot) => _slot = slot;

    /// <summary>Relative local transform matrix applied to the visual for the current frame.</summary>
    public Matrix Value
    {
        get => _slot.Matrix;
        set => _slot.Matrix = value;
    }
}
