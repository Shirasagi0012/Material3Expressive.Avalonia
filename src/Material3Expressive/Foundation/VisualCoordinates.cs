using Avalonia;
using Avalonia.VisualTree;

namespace Material3Expressive.Foundation;

/// <summary>Physical axes of an Avalonia coordinate space. A native RTL mirror can
/// be introduced or cancelled at any boundary, including an LTR child or a parent
/// that bypasses flow direction. Deliberate RenderTransforms are left intact.</summary>
internal static class VisualCoordinates
{
    internal static bool HasMirroredCoordinates(this Visual visual, Visual? relativeTo = null)
    {
        var mirrored = false;
        for (Visual? node = visual; node is not null && node != relativeTo; node = node.GetVisualParent())
            mirrored ^= node.HasMirrorTransform;
        return mirrored;
    }

    /// <summary>Convert a local point between native and physical axes. The
    /// reflection is its own inverse, including for origins outside the bounds.</summary>
    internal static Point ReflectLayoutMirror(this Visual visual, Point point)
        => visual.HasMirroredCoordinates() ? new Point(visual.Bounds.Width - point.X, point.Y) : point;

    /// <summary>Map the physical top left into an ancestor measured from its physical left edge.</summary>
    internal static Point? PhysicalOriginIn(this Visual visual, Visual ancestor)
    {
        var ancestorMirrored = ancestor.HasMirroredCoordinates();
        var mirrored = ancestorMirrored ^ visual.HasMirroredCoordinates(ancestor);
        var position = visual.TranslatePoint(mirrored ? new Point(visual.Bounds.Width, 0) : default, ancestor);
        return ancestorMirrored && position is { } p ? new Point(ancestor.Bounds.Width - p.X, p.Y) : position;
    }
}
