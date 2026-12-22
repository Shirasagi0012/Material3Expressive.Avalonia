using Avalonia;
using Avalonia.Controls;

namespace ComposeAnimation;

/// <summary>
/// Per-connection setup context passed once during <see cref="Flight.PrepareAsync"/> to shuttles
/// created with <see cref="Shuttles.Create"/>.
/// </summary>
public sealed class FlightContext
{
    private readonly Flight _flight;
    private bool _sealed;

    internal FlightContext(Flight flight, FlightEndpointLayer layerA, FlightEndpointLayer layerB)
    {
        _flight = flight;
        A = new FlightEndpointContext(this, layerA);
        B = new FlightEndpointContext(this, layerB);
    }

    /// <summary>The coordinate and scope host of this <see cref="Flight"/> session.</summary>
    public Control Host => _flight.Host;

    /// <summary>Setup for the source endpoint.</summary>
    public FlightEndpointContext A { get; }

    /// <summary>Setup for the destination endpoint.</summary>
    public FlightEndpointContext B { get; }

    /// <summary>
    /// Mounts a temporary control into the Flight overlay for the duration of this session and
    /// returns a controllable <see cref="FlightOverlayLayer"/>.
    /// </summary>
    /// <param name="control">Unparented control to mount temporarily in the overlay.</param>
    /// <param name="size">Optional explicit layout size in DIPs. Omit to use the control's desired size.</param>
    public FlightOverlayLayer AddOverlay(Control control, Size? size = null)
    {
        VerifyOpen();
        ArgumentNullException.ThrowIfNull(control);
        if (size is { } s && (!double.IsFinite(s.Width) || !double.IsFinite(s.Height) || s.Width < 0 || s.Height < 0))
            throw new ArgumentOutOfRangeException(nameof(size), "Overlay size must be finite and non-negative.");

        return _flight.AddOverlayInternal(control, size);
    }

    /// <summary>
    /// Measures a visual's current resting bounds in <see cref="Host"/> local coordinates, excluding
    /// transforms contributed by this <see cref="Flight"/> session.
    /// </summary>
    public Rect MeasureBounds(Visual visual)
    {
        ArgumentNullException.ThrowIfNull(visual);
        return _flight.MeasureBoundsInternal(visual);
    }

    internal FlightPropertyHandle<T> AcquireProperty<T>(FlightEndpointLayer layer, StyledProperty<T> property)
    {
        VerifyOpen();
        ArgumentNullException.ThrowIfNull(property);
        var control = layer.LiveControl ?? throw new InvalidOperationException(
            "Property handles require a Live endpoint. A snapshot contains an already rendered bitmap.");
        if (ReferenceEquals(property, Visual.OpacityProperty))
            throw new InvalidOperationException("Use the endpoint's Opacity or OriginalOpacity.");
        if (ReferenceEquals(property, Visual.RenderTransformProperty) ||
            ReferenceEquals(property, Visual.RenderTransformOriginProperty))
            throw new InvalidOperationException("Use the endpoint's Transform or Place.");
        if (ReferenceEquals(property, Visual.ZIndexProperty))
            throw new InvalidOperationException("Live endpoints keep their native visual-tree stacking order.");

        return _flight.AcquirePropertyInternal(control, property);
    }

    internal void Seal() => _sealed = true;

    private void VerifyOpen()
    {
        if (_sealed)
            throw new InvalidOperationException(
                "FlightContext setup operations (AddOverlay, endpoint Property) are only valid during shuttle preparation.");
    }
}

/// <summary>Setup access to one endpoint of a connection.</summary>
public readonly struct FlightEndpointContext
{
    private readonly FlightContext _context;
    private readonly FlightEndpointLayer _layer;

    internal FlightEndpointContext(FlightContext context, FlightEndpointLayer layer)
    {
        _context = context;
        _layer = layer;
    }

    /// <summary>Resting bounds in the Flight host's coordinate space.</summary>
    public Rect Bounds => _layer.Bounds;

    /// <summary>
    /// Registers a temporary styled property on this Live endpoint during shuttle setup.
    /// Repeated requests share one value. Opacity, transforms and stacking order are reserved.
    /// </summary>
    public FlightPropertyHandle<T> Property<T>(StyledProperty<T> property)
        => _context.AcquireProperty(_layer, property);
}

/// <summary>
/// Animation-priority handle for driving an endpoint's <see cref="StyledProperty{T}"/> during a
/// <see cref="Flight"/> session. Resets to the pre-flight value before each frame sample.
/// </summary>
public readonly struct FlightPropertyHandle<T>
{
    private readonly FlightPropertyScope.PropertySlot<T> _slot;

    internal FlightPropertyHandle(FlightPropertyScope.PropertySlot<T> slot) => _slot = slot;

    /// <summary>Property value contributed for the current frame.</summary>
    public T Value
    {
        get => _slot.Value;
        set => _slot.Value = value;
    }
}
