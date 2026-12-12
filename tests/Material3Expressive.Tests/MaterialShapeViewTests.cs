using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using MaterialShapes;
using MaterialShapes.Controls;
using Xunit;

namespace Material3Expressive.Tests;

public class MaterialShapeViewTests
{
    [AvaloniaTheory]
    [InlineData(Stretch.None, true, 49, 19.5, 2, 1)]
    [InlineData(Stretch.None, false, 0, 0, 2, 1)]
    [InlineData(Stretch.Uniform, true, 10, 0, 80, 40)]
    [InlineData(Stretch.Uniform, false, 0, 0, 80, 40)]
    [InlineData(Stretch.UniformToFill, true, 0, -5, 100, 50)]
    [InlineData(Stretch.UniformToFill, false, 0, 0, 100, 50)]
    [InlineData(Stretch.Fill, true, 0, 0, 100, 40)]
    public void PolygonAndMorphFitTheActualBoundsOfAnOffsetShape(
        Stretch stretch, bool center, double x, double y, double width, double height)
    {
        var polygon = new RoundedPolygon(vertices: [new(2, 3), new(4, 3), new(2, 4)]);
        Check(new MaterialShapeView { Shape = polygon, IsShapeNormalized = false, Stretch = stretch, Center = center });
        Check(new MorphShapeView
        {
            From = polygon, To = polygon, Progress = 0.3, IsShapeNormalized = false, Stretch = stretch, Center = center
        });

        void Check(Control view)
        {
            view.Measure(new Size(100, 40));
            view.Arrange(new Rect(0, 0, 100, 40));
            var bounds = Assert.IsType<StreamGeometry>(view.Clip).Bounds;
            Assert.Equal(x, bounds.X, 4);
            Assert.Equal(y, bounds.Y, 4);
            Assert.Equal(width, bounds.Width, 4);
            Assert.Equal(height, bounds.Height, 4);

            view.Arrange(default);
            Assert.Null(view.Clip);
        }
    }

    [AvaloniaFact]
    public void NormalizedClipUsesTheUnitSquareAndReactsToBoundsModeChanges()
    {
        var view = new MaterialShapeView
        {
            Shape = new RoundedPolygon(vertices: [new(0.25, 0), new(0.75, 0), new(0.25, 1)]),
            Stretch = Stretch.Fill
        };
        view.Measure(new Size(100, 40));
        view.Arrange(new Rect(0, 0, 100, 40));
        Assert.Equal(new Rect(25, 0, 50, 40), view.Clip!.Bounds);
        view.IsShapeNormalized = false;
        Assert.Equal(new Rect(0, 0, 100, 40), view.Clip.Bounds);
        view.Shape = null;
        Assert.Null(view.Clip);
    }
}
