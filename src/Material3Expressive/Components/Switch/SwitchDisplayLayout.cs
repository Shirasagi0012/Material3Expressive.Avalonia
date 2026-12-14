using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Material3Expressive.Foundation;

namespace Material3Expressive.Components;

// Switch's wrapContentSize(Center).requiredSize(52.dp, 32.dp), without the interactive slot.
internal sealed class SwitchDisplayLayout : Decorator
{
    protected override Size MeasureOverride(Size availableSize)
    {
        Child?.Measure(Size.Infinity);
        return Child is SwitchTrack track ? track.TrackSize : default;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var scale = LayoutHelper.GetLayoutScale(this);
        if (Child is SwitchTrack track)
        {
            var size = track.TrackSize;
            track.Arrange(new Rect(MathUtils.RoundToInt((finalSize.Width - size.Width) * scale / 2) / scale,
                MathUtils.RoundToInt((finalSize.Height - size.Height) * scale / 2) / scale, size.Width, size.Height));
        }
        return finalSize;
    }
}
