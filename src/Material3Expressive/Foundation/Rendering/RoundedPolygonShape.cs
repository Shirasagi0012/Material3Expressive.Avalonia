// MaterialShapes.kt: RoundedPolygon.toShape at the fixed AndroidX baseline. Apache-2.0.
using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;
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
    private Point _start;
    private (Point First, Point Second, Point End)[]? _segments;
    private Rect _controlBounds;

    public override PathGeometry CreateOutline(Size size, FlowDirection layoutDirection, double density)
    {
        EnsureSource();
        var result = new PathGeometry { FillRule = FillRule.NonZero };
        using var output = result.Open();
        Draw(output, new Rect(size), (float)density, _start, _segments!, _controlBounds);
        return result;
    }

    internal override Action<IGeometryContext, Rect> CaptureOutline(FlowDirection direction, double density)
    {
        EnsureSource();
        var start = _start;
        var segments = _segments!;
        var bounds = _controlBounds;
        return (path, rect) => Draw(path, rect, (float)density, start, segments, bounds);
    }

    private void EnsureSource()
    {
        if (_segments is null || _sourcePolygon != Polygon || _sourceAngle != StartAngle)
        {
            var source = new PathGeometry();
            using (var context = source.Open()) context.DrawRoundedPolygon(Polygon, StartAngle);
            var figure = source.Figures![0];
            _start = figure.StartPoint;
            _segments = figure.Segments!.Cast<BezierSegment>()
                .Select(cubic => (cubic.Point1, cubic.Point2, cubic.Point3)).ToArray();
            // Compose Path.getBounds includes Bézier controls. Avalonia Geometry.Bounds may be tight.
            using var path = ShapeGeometry.ToSkiaPath(source);
            var bounds = path.Bounds;
            _controlBounds = new Rect(new Point(bounds.Left, bounds.Top), new Point(bounds.Right, bounds.Bottom));
            _sourcePolygon = Polygon;
            _sourceAngle = StartAngle;
        }
    }

    private static void Draw(IGeometryContext output, Rect rect, float scale, Point start,
        (Point First, Point Second, Point End)[] segments, Rect bounds)
    {
        var width = (float)rect.Width * scale;
        var height = (float)rect.Height * scale;
        var dx = width / 2 - ((float)bounds.Left * width + (float)bounds.Right * width) / 2;
        var dy = height / 2 - ((float)bounds.Top * height + (float)bounds.Bottom * height) / 2;
        Point Fit(Point p) => new(rect.X + ((float)p.X * width + dx) / scale, rect.Y + ((float)p.Y * height + dy) / scale);

        output.BeginFigure(Fit(start));
        foreach (var cubic in segments)
            output.CubicBezierTo(Fit(cubic.First), Fit(cubic.Second), Fit(cubic.End));
        output.EndFigure(true);
    }
}
