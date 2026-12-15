using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Material3Expressive.Foundation.Rendering;
using Xunit;

namespace Material3Expressive.Tests;

public class ScaledLayerClipTests
{
    [AvaloniaFact]
    public void EachEdgeRoundsOutFromTheActualPivotAndReleasesAtFullOpacity()
    {
        using var clock = new MotionTestClockScope();
        var scope = clock.Scope.CreateChild("Scale and fade");
        var layer = new Border
        {
            RenderTransform = new ScaleTransform(.75, .875),
            RenderTransformOrigin = new RelativePoint(15, 10, RelativeUnit.Absolute),
            Opacity = .5
        };
        ScaledLayerClip.Bind(scope, layer);
        layer.Measure(new Size(100, 50));
        layer.Arrange(new Rect(0, 0, 100, 50));
        var clip = Assert.IsType<RectangleGeometry>(layer.Clip);
        Assert.Equal(-1, clip.Rect.Left);
        Assert.Equal(100 + 1d / 3, clip.Rect.Right, 8);
        Assert.Equal(-2d / 7, clip.Rect.Top, 8);
        Assert.Equal(50, clip.Rect.Bottom, 8);
        layer.RenderTransformOrigin = RelativePoint.TopLeft;
        Assert.Equal(new Point(0, 0), clip.Rect.TopLeft);
        Assert.Equal(100, clip.Rect.Right);
        layer.RenderTransform = new ScaleTransform(1.125, 1.25);
        Assert.Equal(113 / 1.125, clip.Rect.Right, 8);
        Assert.Equal(63 / 1.25, clip.Rect.Bottom, 8);

        layer.Opacity = 1;
        Assert.Null(layer.Clip);
        layer.Opacity = .8;
        Assert.Same(clip, layer.Clip);
        scope.Dispose();
        Assert.Null(layer.Clip);
        layer.Opacity = .3;
        Assert.Null(layer.Clip);
    }

    [AvaloniaFact]
    public void ExistingTemplateClipSurvivesFadeAndDetach()
    {
        using var clock = new MotionTestClockScope();
        var scope = clock.Scope.CreateChild("Custom clip");
        var shape = new EllipseGeometry(new Rect(30, 30, 5, 5));
        var layer = new Border { Clip = shape, Opacity = .5 };
        ScaledLayerClip.Bind(scope, layer);
        Assert.Same(shape, layer.Clip);
        Assert.True(layer.ClipToBounds);
        layer.Opacity = 1;
        Assert.False(layer.ClipToBounds);
        layer.Opacity = .25;
        scope.Dispose();
        Assert.Same(shape, layer.Clip);
        Assert.False(layer.ClipToBounds);
    }
}
