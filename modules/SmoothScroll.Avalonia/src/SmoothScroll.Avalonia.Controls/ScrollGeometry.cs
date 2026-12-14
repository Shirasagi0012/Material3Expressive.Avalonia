using Avalonia;
using SmoothScroll.Avalonia.Interaction;

namespace SmoothScroll.Avalonia.Controls;

internal static class ScrollGeometry
{
    public static (double Minimum, double Maximum) ZoomLimits(double minimum, double maximum) =>
        minimum <= maximum ? (minimum, maximum) : (maximum, minimum);

    public static double ConstrainZoom(double value, double minimum, double maximum)
    {
        var limits = ZoomLimits(minimum, maximum);
        return Math.Clamp(double.IsNaN(value) ? 1 : value, limits.Minimum, limits.Maximum);
    }

    public static void ValidateZoomCenter(Point? centerPoint)
    {
        if (centerPoint is { } point && (!double.IsFinite(point.X) || !double.IsFinite(point.Y)))
            throw new ArgumentOutOfRangeException(nameof(centerPoint), centerPoint, "The zoom center must be finite.");
    }

    public static (double Minimum, double Maximum) CalculateAxisRange(
        double scaledExtent,
        double viewport,
        double alignment) =>
        InteractionTrackerContentBounds.CalculateAxisRange(scaledExtent, viewport, alignment);

    public static Vector ToTrackerPosition(
        Vector offset,
        Vector minimum,
        Vector maximum) =>
        ClampTrackerPosition(offset + minimum, minimum, maximum);

    public static Vector FromTrackerPosition(
        Vector position,
        Vector minimum,
        Vector maximum)
    {
        var range = maximum - minimum;
        var offset = position - minimum;
        return new Vector(
            Math.Clamp(offset.X, 0, Math.Max(range.X, 0)),
            Math.Clamp(offset.Y, 0, Math.Max(range.Y, 0)));
    }

    public static Vector ClampTrackerPosition(
        Vector position,
        Vector minimum,
        Vector maximum) =>
        new(
            Math.Clamp(position.X, minimum.X, maximum.X),
            Math.Clamp(position.Y, minimum.Y, maximum.Y));
}
