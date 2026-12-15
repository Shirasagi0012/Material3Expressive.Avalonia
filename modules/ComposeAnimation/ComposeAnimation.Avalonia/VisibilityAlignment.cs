using Avalonia;
using Avalonia.Media;

namespace ComposeAnimation;

/// <summary>Logical horizontal alignment; Start and End respect FlowDirection.</summary>
public enum VisibilityAlignment
{
    TopStart,
    Top,
    TopEnd,
    Start,
    Center,
    End,
    BottomStart,
    Bottom,
    BottomEnd
}

internal static class VisibilityAlignmentExtensions
{
    internal static Point Align(this VisibilityAlignment alignment, Size child, Size available,
        FlowDirection flowDirection, double density = 0)
    {
        double x = alignment switch {
            VisibilityAlignment.TopStart or VisibilityAlignment.Start or VisibilityAlignment.BottomStart => 0d,
            VisibilityAlignment.TopEnd or VisibilityAlignment.End or VisibilityAlignment.BottomEnd => 1d,
            _ => 0.5
        };
        double y = alignment switch {
            VisibilityAlignment.TopStart or VisibilityAlignment.Top or VisibilityAlignment.TopEnd => 0d,
            VisibilityAlignment.BottomStart or VisibilityAlignment.Bottom or VisibilityAlignment.BottomEnd => 1d,
            _ => 0.5
        };

        if (flowDirection == FlowDirection.RightToLeft) x = 1 - x;

        // Compose BiasAlignment rounds physical pixel ties toward positive infinity.
        // Continuous layout callers defer rounding to the framework.
        double Resolve(double offset) => density > 0 ? Math.Floor(offset * density + .5) / density : offset;
        return new Point(Resolve((available.Width - child.Width) * x), Resolve((available.Height - child.Height) * y));
    }
}
