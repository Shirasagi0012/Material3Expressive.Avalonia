using Avalonia;
using ComposeAnimation;

namespace Catalog.Demos.LookaheadPages;

public sealed class ForecastPanel : LookaheadPanel
{
    protected override LookaheadMeasureResult MeasureLayout(
        LookaheadMeasureContext context, LayoutConstraints constraints)
    {
        return PlaceTag(context, constraints, null);
    }

    protected override LookaheadMeasureResult MeasureApproach(
        LookaheadMeasureContext context, LayoutConstraints constraints)
    {
        // The outline jumps to the tag's future position inside this panel,
        // even when the panel is still too narrow to contain the outline.
        return PlaceTag(context, constraints, context.TargetBounds(Children[1]));
    }

    private LookaheadMeasureResult PlaceTag(
        LookaheadMeasureContext context, LayoutConstraints constraints, Rect? forecast)
    {
        var size = constraints.MaxSize;
        var tagSize = new Size(96, 56);
        var outline = context.Measure(Children[0], LayoutConstraints.Fixed(tagSize));
        var tag = context.Measure(Children[1], LayoutConstraints.Fixed(tagSize));
        return context.Layout(size, placement =>
        {
            var area = placement.FinalSize;
            var slot = new Rect(area.Width - tagSize.Width - 16, (area.Height - tagSize.Height) / 2,
                tagSize.Width, tagSize.Height);
            placement.Arrange(outline, forecast ?? slot);
            placement.Arrange(tag, slot);
        });
    }
}
