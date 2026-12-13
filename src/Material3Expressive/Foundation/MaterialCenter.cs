using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace Material3Expressive.Foundation;

/// <summary>Single child Box with Alignment.Center. At half pixels BiasAlignment rounds
/// toward positive infinity, whereas native Center alignment rounds to even.</summary>
internal sealed class MaterialCenter : Decorator
{
    // BiasAlignment rounds the physical center after resolving direction. A
    // parent mirror would turn the +0.5 px tie into -0.5 px for an RTL child.
    protected override bool BypassFlowDirectionPolicies => true;

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Child is not { } child) return finalSize;
        var scale = LayoutHelper.GetLayoutScale(this);
        var padding = UseLayoutRounding ? LayoutHelper.RoundLayoutThickness(Padding, scale) : Padding;
        var space = new Rect(finalSize).Deflate(padding);
        var size = child.DesiredSize.Constrain(space.Size);
        child.Arrange(CenteredBounds(space, size, scale));
        return finalSize;
    }

    internal static Rect CenteredBounds(Rect space, Size size, double scale, bool mirrored = false)
    {
        var x = MathUtils.CenterOffset(space.Width, size.Width, scale);
        if (mirrored) x = space.Width - size.Width - x;
        return new Rect(space.X + x, space.Y + MathUtils.CenterOffset(space.Height, size.Height, scale),
            size.Width, size.Height);
    }
}
