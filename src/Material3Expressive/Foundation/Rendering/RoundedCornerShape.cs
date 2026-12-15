using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;

namespace Material3Expressive.Foundation.Rendering;

/// <summary>A rounded rectangle with logical DIP or percentage corners. Percentages use the smaller side.</summary>
public sealed class RoundedCornerShape : MaterialShape
{
    public static readonly StyledProperty<RelativeScalar> TopStartProperty = CutCornerShape.TopStartProperty.AddOwner<RoundedCornerShape>();
    public static readonly StyledProperty<RelativeScalar> TopEndProperty = CutCornerShape.TopEndProperty.AddOwner<RoundedCornerShape>();
    public static readonly StyledProperty<RelativeScalar> BottomEndProperty = CutCornerShape.BottomEndProperty.AddOwner<RoundedCornerShape>();
    public static readonly StyledProperty<RelativeScalar> BottomStartProperty = CutCornerShape.BottomStartProperty.AddOwner<RoundedCornerShape>();
    public RelativeScalar TopStart { get => GetValue(TopStartProperty); set => SetValue(TopStartProperty, value); }
    public RelativeScalar TopEnd { get => GetValue(TopEndProperty); set => SetValue(TopEndProperty, value); }
    public RelativeScalar BottomEnd { get => GetValue(BottomEndProperty); set => SetValue(BottomEndProperty, value); }
    public RelativeScalar BottomStart { get => GetValue(BottomStartProperty); set => SetValue(BottomStartProperty, value); }

    public RoundedCornerShape() { }
    public RoundedCornerShape(double size) : this(new RelativeScalar(size, RelativeUnit.Absolute)) { }
    public RoundedCornerShape(RelativeScalar size) => TopStart = TopEnd = BottomEnd = BottomStart = size;

    internal LogicalCorners Corners => new(TopStart, TopEnd, BottomEnd, BottomStart);

    public override PathGeometry CreateOutline(Size size, FlowDirection layoutDirection, double density) =>
        RoundedRectangleGeometry.Create(new Rect(size), Resolve(Corners, size, layoutDirection, density));

    internal override Action<IGeometryContext, Rect> CaptureOutline(FlowDirection direction, double density)
    {
        var snapshot = Corners;
        return (path, rect) => RoundedRectangleGeometry.Draw(path, rect, Resolve(snapshot, rect.Size, direction, density));
    }

    private static CornerRadius Resolve(LogicalCorners logical, Size size, FlowDirection direction, double density)
    {
        var corners = logical.Resolve(size, (float)density, normalize: true);
        return direction == FlowDirection.RightToLeft
            ? new(corners.TopRight, corners.TopLeft, corners.BottomLeft, corners.BottomRight)
            : corners;
    }
}
