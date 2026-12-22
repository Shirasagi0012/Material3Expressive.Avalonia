using Avalonia.Controls;

namespace ComposeAnimation;

/// <summary>Presentation mode for one endpoint of a <see cref="Flight"/> connection.</summary>
public enum FlightEndpointMode
{
    /// <summary>Animate the live, mounted control in place without reparenting it.</summary>
    Live,

    /// <summary>Capture a static bitmap snapshot once during preparation and animate it in the overlay.</summary>
    Snapshot,
}

/// <summary>Describes one endpoint (A or B) of a <see cref="Flight"/> connection.</summary>
public readonly struct FlightEndpoint
{
    internal FlightEndpoint(Control control, FlightEndpointMode mode, double? rasterScale)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (rasterScale is { } scale && (!double.IsFinite(scale) || scale <= 0))
            throw new ArgumentOutOfRangeException(nameof(rasterScale), "Raster scale must be a finite positive number.");

        Control = control;
        Mode = mode;
        RasterScale = rasterScale;
    }

    /// <summary>The control participating at this endpoint.</summary>
    public Control Control { get; }

    /// <summary>Whether this endpoint animates in place (<see cref="FlightEndpointMode.Live"/>) or as a bitmap snapshot.</summary>
    public FlightEndpointMode Mode { get; }

    /// <summary>Optional snapshot rasterization scale override. Null uses the host TopLevel's RenderScaling.</summary>
    public double? RasterScale { get; }

    internal bool IsValid => Control is not null;

    /// <summary>Implicitly treats a plain <see cref="Control"/> as <see cref="Flight.Live(Control)"/>.</summary>
    public static implicit operator FlightEndpoint(Control control) => Flight.Live(control);
}
