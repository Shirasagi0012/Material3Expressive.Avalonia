using Avalonia;
using Avalonia.Media;

namespace ComposeAnimation.Test;

public class SharedBoundsScaleTest
{
    [Theory]
    [InlineData(SharedContentScale.FillWidth, 0, -15, 80, 80)]
    [InlineData(SharedContentScale.FillHeight, 15, 0, 50, 50)]
    [InlineData(SharedContentScale.FillBounds, 0, 0, 80, 50)]
    [InlineData(SharedContentScale.Fit, 15, 0, 50, 50)]
    [InlineData(SharedContentScale.Crop, 0, -15, 80, 80)]
    [InlineData(SharedContentScale.Inside, 30, 15, 20, 20)]
    [InlineData(SharedContentScale.None, 30, 15, 20, 20)]
    public Task ScaleEachEndpointFromItsOwnLayout(SharedContentScale policy, double x, double y, double w, double h)
        => OnUi(() =>
        {
            var bounds = new SharedBounds { ContentScale = policy };
            Assert.Equal(new Rect(x + 3, y + 5, w, h), bounds.ContentRect(new Rect(3, 5, 80, 50), new Size(20, 20), 4));
        });

    [Fact]
    public Task AlignTheRoundedLayerAndDrawAtTheExactScale() => OnUi(() =>
    {
        var bounds = new SharedBounds();
        var rect = new Rect(10, 3, 15, 20);
        Assert.Equal(SharedContentScale.FillWidth, bounds.ContentScale);
        // 15 * 3/8 = 5.625 DIP, rounds to 23 physical px. Center the 57 px
        // of free space at 29 px, then draw the original 5.625 DIP.
        Assert.Equal(new Rect(10, 10.25, 15, 5.625), bounds.ContentRect(rect, new Size(8, 3), 4));
        bounds.ContentScale = SharedContentScale.Inside;
        bounds.ScaleAlignment = VisibilityAlignment.BottomStart;
        bounds.FlowDirection = FlowDirection.RightToLeft;
        Assert.Equal(new Rect(17, 20, 8, 3), bounds.ContentRect(rect, new Size(8, 3), 4));
        Assert.Equal(new Rect(10, 8, 15, 15), bounds.ContentRect(rect, new Size(40, 40), 4));
        bounds.ResizeMode = SharedBoundsResizeMode.RemeasureToBounds;
        Assert.Equal(rect, bounds.ContentRect(rect, new Size(40, 40), 4));
    });
}
