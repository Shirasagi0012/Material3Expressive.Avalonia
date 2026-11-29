// MaterialShapes.kt: RoundedPolygon.toShape at the fixed AndroidX baseline. Apache-2.0.
using Avalonia;
using Avalonia.Media;
using MaterialShapes;

namespace Material3Expressive.Foundation.Rendering;

/// <summary>A Material polygon stretched to the container axes and centered by its path control points.</summary>
public sealed class RoundedPolygonShape : MaterialShape
{
    public static readonly StyledProperty<RoundedPolygon> PolygonProperty =
        AvaloniaProperty.Register<RoundedPolygonShape, RoundedPolygon>(nameof(Polygon), MaterialShapeCatalog.Circle,
            validate: polygon => polygon is not null);
    public static readonly StyledProperty<int> StartAngleProperty =
        AvaloniaProperty.Register<RoundedPolygonShape, int>(nameof(StartAngle));

    public RoundedPolygon Polygon { get => GetValue(PolygonProperty); set => SetValue(PolygonProperty, value); }
    public int StartAngle { get => GetValue(StartAngleProperty); set => SetValue(StartAngleProperty, value); }

    public RoundedPolygonShape() { }
    public RoundedPolygonShape(RoundedPolygon polygon, int startAngle = 0)
    {
        Polygon = polygon;
        StartAngle = startAngle;
    }

    private RoundedPolygon? _sourcePolygon;
    private int _sourceAngle;
    private PathFigure? _figure;
    private Rect _controlBounds;

    public override PathGeometry CreateOutline(Size size, FlowDirection layoutDirection, double density)
    {
        if (_figure is null || _sourcePolygon != Polygon || _sourceAngle != StartAngle)
        {
            var source = new PathGeometry();
            using (var context = source.Open()) context.DrawRoundedPolygon(Polygon, StartAngle);
            _figure = source.Figures![0];
            // Compose Path.getBounds includes Bézier controls. Avalonia Geometry.Bounds may be tight.
            using var path = ShapeGeometry.ToSkiaPath(source);
            var bounds = path.Bounds;
            _controlBounds = new Rect(new Point(bounds.Left, bounds.Top), new Point(bounds.Right, bounds.Bottom));
            _sourcePolygon = Polygon;
            _sourceAngle = StartAngle;
        }

        var scale = (float)density;
        var width = (float)size.Width * scale;
        var height = (float)size.Height * scale;
        var dx = width / 2 - ((float)_controlBounds.Left * width + (float)_controlBounds.Right * width) / 2;
        var dy = height / 2 - ((float)_controlBounds.Top * height + (float)_controlBounds.Bottom * height) / 2;
        Point Fit(Point p) => new(((float)p.X * width + dx) / scale, ((float)p.Y * height + dy) / scale);

        var result = new PathGeometry { FillRule = FillRule.NonZero };
        using var output = result.Open();
        output.BeginFigure(Fit(_figure.StartPoint), true);
        foreach (BezierSegment cubic in _figure.Segments!)
            output.CubicBezierTo(Fit(cubic.Point1), Fit(cubic.Point2), Fit(cubic.Point3));
        output.EndFigure(true);
        return result;
    }
}
