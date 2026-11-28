// DatePicker.YearPicker and LazyGridDsl.GridCells.Fixed, pinned AndroidX baseline. Apache-2.0.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Material3Expressive.Foundation;

namespace Material3Expressive.Components;

internal sealed class DateYearRow : Panel
{
    internal const int Columns = 3;

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (var child in Children) child.Measure(Size.Infinity);
        var naturalWidth = Children.Max(c => c.DesiredSize.Width) * Columns;
        return new Size(double.IsFinite(availableSize.Width) ? availableSize.Width : naturalWidth,
            Children.Max(c => c.DesiredSize.Height));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var scale = LayoutHelper.GetLayoutScale(this);
        var pixels = MathUtils.DipToPx(finalSize.Width, scale);
        var slot = pixels / Columns;
        var remainder = pixels % Columns;
        var start = 0;
        for (var i = 0; i < Children.Count; i++)
        {
            var width = slot + (i < remainder ? 1 : 0);
            var child = Children[i];
            var childWidth = MathUtils.DipToPx(child.DesiredSize.Width, scale);
            child.Arrange(new Rect((start + (width - childWidth) / 2) / scale, 0, childWidth / scale, finalSize.Height));
            start += width;
        }
        return finalSize;
    }
}
