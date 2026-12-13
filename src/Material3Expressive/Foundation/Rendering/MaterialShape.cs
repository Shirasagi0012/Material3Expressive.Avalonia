// CornerBasedShape.kt / CutCornerShape.kt, pinned AndroidX baseline; Apache-2.0.
using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;
using Material3Expressive.Foundation.Interaction;
using SkiaSharp;

namespace Material3Expressive.Foundation.Rendering;

/// <summary>A size-dependent, closed container outline. Changes to Avalonia properties invalidate its consumers.</summary>
public abstract class MaterialShape : AvaloniaObject
{
    /// <summary>Creates a new closed path in physical left-to-right DIP coordinates for the supplied layout direction.</summary>
    /// <remarks>Density is supplied for algorithms evaluated in physical pixels. Return enclosed, non-overlapping contours.</remarks>
    public abstract PathGeometry CreateOutline(Size size, FlowDirection layoutDirection, double density);

    // A writer must never close over an AvaloniaObject. Third-party shapes continue
    // to use CreateOutline on the UI thread.
    internal virtual Action<IGeometryContext, Rect>? CaptureOutline(FlowDirection direction, double density) => null;
}

internal readonly record struct LogicalCorners(RelativeScalar TopStart, RelativeScalar TopEnd,
    RelativeScalar BottomEnd, RelativeScalar BottomStart)
{
    // CornerSize.toPx. Preserve the percentage conversion and Float operation order.
    internal CornerRadius Resolve(Size size, float scale = 1, bool normalize = false)
    {
        var physical = new Size((float)size.Width * scale, (float)size.Height * scale);
        var minimum = (float)Math.Min(physical.Width, physical.Height);
        float Pixels(RelativeScalar corner) => corner.Unit == RelativeUnit.Relative
            ? minimum * (((float)corner.Scalar * 100f) / 100f) : (float)corner.Scalar * scale;
        var corners = new CornerRadius(Pixels(TopStart), Pixels(TopEnd), Pixels(BottomEnd), Pixels(BottomStart));
        if (normalize) corners = CornerShape.Normalize(corners, physical);
        return new((float)corners.TopLeft / scale, (float)corners.TopRight / scale,
            (float)corners.BottomRight / scale, (float)corners.BottomLeft / scale);
    }
}

/// <summary>A rectangle with four logical cut corners. Absolute lengths are DIP; percentages use the smaller side.</summary>
public sealed class CutCornerShape : MaterialShape
{
    public static readonly StyledProperty<RelativeScalar> TopStartProperty =
        AvaloniaProperty.Register<CutCornerShape, RelativeScalar>(nameof(TopStart), new(0, RelativeUnit.Absolute), validate: ValidCorner);
    public static readonly StyledProperty<RelativeScalar> TopEndProperty =
        AvaloniaProperty.Register<CutCornerShape, RelativeScalar>(nameof(TopEnd), new(0, RelativeUnit.Absolute), validate: ValidCorner);
    public static readonly StyledProperty<RelativeScalar> BottomEndProperty =
        AvaloniaProperty.Register<CutCornerShape, RelativeScalar>(nameof(BottomEnd), new(0, RelativeUnit.Absolute), validate: ValidCorner);
    public static readonly StyledProperty<RelativeScalar> BottomStartProperty =
        AvaloniaProperty.Register<CutCornerShape, RelativeScalar>(nameof(BottomStart), new(0, RelativeUnit.Absolute), validate: ValidCorner);
    private static bool ValidCorner(RelativeScalar value) => double.IsFinite(value.Scalar) && value.Scalar >= 0
        && (value.Unit != RelativeUnit.Relative || value.Scalar <= 1);

    public RelativeScalar TopStart { get => GetValue(TopStartProperty); set => SetValue(TopStartProperty, value); }
    public RelativeScalar TopEnd { get => GetValue(TopEndProperty); set => SetValue(TopEndProperty, value); }
    public RelativeScalar BottomEnd { get => GetValue(BottomEndProperty); set => SetValue(BottomEndProperty, value); }
    public RelativeScalar BottomStart { get => GetValue(BottomStartProperty); set => SetValue(BottomStartProperty, value); }

    public CutCornerShape() { }
    public CutCornerShape(double size) : this(new RelativeScalar(size, RelativeUnit.Absolute)) { }
    public CutCornerShape(RelativeScalar size) => TopStart = TopEnd = BottomEnd = BottomStart = size;
    internal bool IsRectangle => TopStart.Scalar + TopEnd.Scalar + BottomEnd.Scalar + BottomStart.Scalar == 0;

    internal LogicalCorners Corners => new(TopStart, TopEnd, BottomEnd, BottomStart);

    public override PathGeometry CreateOutline(Size size, FlowDirection layoutDirection, double density) =>
        CreateOutline(size, layoutDirection, density, Corners.Resolve(size, (float)density));

    internal override Action<IGeometryContext, Rect> CaptureOutline(FlowDirection direction, double density)
    {
        var snapshot = Corners;
        return (path, rect) => Draw(path, rect, direction, (float)density, snapshot.Resolve(rect.Size, (float)density));
    }

    internal static PathGeometry CreateOutline(Size size, FlowDirection layoutDirection, double density, CornerRadius corners)
    {
        var geometry = new PathGeometry { FillRule = FillRule.NonZero };
        using var path = geometry.Open();
        Draw(path, new Rect(size), layoutDirection, (float)density, corners);
        return geometry;
    }

    private static void Draw(IGeometryContext path, Rect rect, FlowDirection layoutDirection, float scale, CornerRadius corners)
    {
        var width = (float)rect.Width * scale; var height = (float)rect.Height * scale;
        var minimum = MathF.Min(width, height);
        var start = (float)corners.TopLeft * scale; var end = (float)corners.TopRight * scale;
        var bottomEnd = (float)corners.BottomRight * scale; var bottomStart = (float)corners.BottomLeft * scale;
        if (start + bottomStart > minimum)
        {
            var fit = minimum / (start + bottomStart);
            start *= fit; bottomStart *= fit;
        }
        if (end + bottomEnd > minimum)
        {
            var fit = minimum / (end + bottomEnd);
            end *= fit; bottomEnd *= fit;
        }
        if (layoutDirection == FlowDirection.RightToLeft)
        {
            (start, end) = (end, start);
            (bottomStart, bottomEnd) = (bottomEnd, bottomStart);
        }
        Point Dip(float x, float y) => new(rect.X + x / scale, rect.Y + y / scale);
        path.BeginFigure(Dip(0, start));
        path.LineTo(Dip(start, 0));
        path.LineTo(Dip(width - end, 0));
        path.LineTo(Dip(width, end));
        path.LineTo(Dip(width, height - bottomEnd));
        path.LineTo(Dip(width - bottomEnd, height));
        path.LineTo(Dip(bottomStart, height));
        path.LineTo(Dip(0, height - bottomStart));
        path.EndFigure(true);
    }
}

internal static class ShapeGeometry
{
    // PathGeometry's invariant SVG representation preserves curves and fill rules without
    // depending on Avalonia's private backend geometry. Same bridge as TooltipCaret.
    internal static SKPath ToSkiaPath(PathGeometry geometry, float density = 1, Matrix? localToPhysical = null)
    {
        var data = geometry.ToString();
        if (data.StartsWith("F0 ", StringComparison.Ordinal) || data.StartsWith("F1 ", StringComparison.Ordinal)) data = data[3..];
        using var source = string.IsNullOrWhiteSpace(data) ? new SKPath() : SKPath.ParseSvgPathData(data)
            ?? throw new InvalidOperationException("Unable to read the material shape path.");
        source.FillType = geometry.FillRule == FillRule.EvenOdd ? SKPathFillType.EvenOdd : SKPathFillType.Winding;
        var transform = geometry.Transform?.Value ?? Matrix.Identity;
        if (localToPhysical is { } direction) transform *= direction;
        return Transform(source, transform, density);
    }

    internal static SKPath Transform(SKPath source, Matrix transform, float density)
    {
        var matrix = transform * Matrix.CreateScale(density, density);
        using var builder = new SKPathBuilder();
        builder.AddPath(source, new SKMatrix((float)matrix.M11, (float)matrix.M21, (float)matrix.M31,
            (float)matrix.M12, (float)matrix.M22, (float)matrix.M32, 0, 0, 1));
        var path = builder.Detach();
        path.FillType = source.FillType;
        return path;
    }
}
