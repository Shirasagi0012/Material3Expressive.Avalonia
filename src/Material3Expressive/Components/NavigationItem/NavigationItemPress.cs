using Avalonia;
using Avalonia.Layout;
using Material3Expressive.Foundation;

namespace Material3Expressive.Components;

// NavigationBar.kt and NavigationItem.kt use the measured item width and
// 12dp. NavigationRail.kt uses its token width and no vertical displacement.
internal static class NavigationItemPress
{
    internal static Point TopIcon(Layoutable item, Point origin, double indicatorWidth) =>
        new(origin.X - HorizontalOffset(item, item.Bounds.Width, indicatorWidth), origin.Y - 12);

    internal static Point RegularRail(Layoutable item, Point origin, double itemWidth, double indicatorWidth) =>
        new(origin.X - HorizontalOffset(item, itemWidth, indicatorWidth), origin.Y);

    private static double HorizontalOffset(Layoutable item, double itemWidth, double indicatorWidth)
    {
        var scale = LayoutHelper.GetLayoutScale(item);
        var itemPx = MathUtils.DipToPx((float)itemWidth, (float)scale);
        var indicatorPx = MathUtils.DipToPx((float)indicatorWidth, (float)scale);
        return (itemPx - indicatorPx) / (2 * scale);
    }
}
