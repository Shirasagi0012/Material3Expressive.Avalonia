using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace Material3Expressive.Foundation;

/// <summary>Single child Box with Alignment.Center. At half pixels BiasAlignment rounds
/// toward positive infinity, whereas native Center alignment rounds to even.</summary>
internal sealed class MaterialCenter : Decorator
{
    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Child is not { } child) return finalSize;
        var scale = LayoutHelper.GetLayoutScale(this);
        var padding = UseLayoutRounding ? LayoutHelper.RoundLayoutThickness(Padding, scale) : Padding;
        var space = new Rect(finalSize).Deflate(padding);
        var size = child.DesiredSize.Constrain(space.Size);
        child.Arrange(new Rect(
            space.X + MathUtils.CenterOffset(space.Width, size.Width, scale),
            space.Y + MathUtils.CenterOffset(space.Height, size.Height, scale),
            size.Width, size.Height));
        return finalSize;
    }
}
