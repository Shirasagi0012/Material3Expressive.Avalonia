namespace ComposeAnimation;

/// <summary>
/// Frame input delivered to a <see cref="Flight"/> shuttle callback for one connection.
/// </summary>
public readonly struct FlightFrame
{
    internal FlightFrame(FlightEndpointLayer a, FlightEndpointLayer b, double progress)
    {
        A = a;
        B = b;
        Progress = progress;
    }

    /// <summary>Endpoint A layer (corresponding to progress 0 by convention).</summary>
    public FlightEndpointLayer A { get; }

    /// <summary>Endpoint B layer (corresponding to progress 1 by convention).</summary>
    public FlightEndpointLayer B { get; }

    /// <summary>
    /// Shared linear timeline position in [0, 1]. Apply local curves to this value when sampling.
    /// </summary>
    public double Progress { get; }
}
