// Material3 internal/AccessibilityUtil.kt, IncreaseHorizontal/VerticalSemanticsBounds.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace Material3Expressive.Foundation;

internal static class SemanticsBounds
{
    internal static Rect Expand(Control owner, Orientation axis)
    {
        if (TopLevel.GetTopLevel(owner) is not { } root || owner.TransformToVisual(root) is not { } transform)
            return default;

        // Round one side before doubling it, in local physical pixels. Transform
        // the expanded box only after padding, without changing layout or hit tests.
        var side = MathUtils.DipToPx(10f, (float)root.RenderScaling) / root.RenderScaling;
        var padding = axis == Orientation.Horizontal ? new Thickness(side, 0) : new Thickness(0, side);
        return new Rect(owner.Bounds.Size).Inflate(padding).TransformToAABB(transform);
    }
}
