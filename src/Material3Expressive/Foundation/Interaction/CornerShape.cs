using Avalonia;
using Material3Expressive.Foundation.Rendering;

namespace Material3Expressive.Foundation.Interaction;

// RoundedCornerShape's CornerSize values retain their size dependency across interpolation.
// Only the public CornerRadius adapter knows about the legacy Full=1000 convention.
internal abstract record CornerShape
{
    private const double FullValue = 1000;
    public static readonly CornerRadius Full = new(FullValue);
    internal const float CircleFraction = .5f;

    internal static RoundedCornerShape ToRoundedShape(CornerRadius corners)
    {
        static RelativeScalar Corner(double value) => value == FullValue
            ? new(CircleFraction, RelativeUnit.Relative) : new(value, RelativeUnit.Absolute);
        return new() { TopStart = Corner(corners.TopLeft), TopEnd = Corner(corners.TopRight),
            BottomEnd = Corner(corners.BottomRight), BottomStart = Corner(corners.BottomLeft) };
    }

    public abstract CornerRadius Resolve(Size size);
    internal virtual bool IsCut => false;

    internal static CornerShape? FromMaterialShape(MaterialShape? shape) => shape switch
    {
        CutCornerShape cut => new Logical(cut.Corners, true),
        RoundedCornerShape round => new Logical(round.Corners, false),
        _ => null
    };

    // Interpolatable.lerp falls back to the nearer endpoint for different shape families.
    // Keep the endpoint itself so a later reversal retains upstream shape equality.
    internal static CornerShape Interpolate(CornerShape from, CornerShape to, float progress) =>
        from == to || from.IsCut != to.IsCut ? progress < .5f ? from : to : new Blend(from, to, progress);

    internal sealed record Defined(CornerRadius Corners, float FullFraction = CircleFraction) : CornerShape
    {
        // Unit metadata must not distinguish two identical all-DIP shapes.
        public float FullFraction { get; } = Corners.TopLeft == FullValue || Corners.TopRight == FullValue
            || Corners.BottomRight == FullValue || Corners.BottomLeft == FullValue ? FullFraction : CircleFraction;

        public override CornerRadius Resolve(Size size)
        {
            float Corner(double value) => value == FullValue && size.Width > 0 && size.Height > 0
                ? (float)Math.Min(size.Width, size.Height) * FullFraction : (float)value;
            return new(Corner(Corners.TopLeft), Corner(Corners.TopRight),
                Corner(Corners.BottomRight), Corner(Corners.BottomLeft));
        }
    }

    internal sealed record Blend(CornerShape From, CornerShape To, float Progress) : CornerShape
    {
        internal override bool IsCut => From.IsCut;
        public override CornerRadius Resolve(Size size) =>
            AnimatedCornerRadius.Lerp(From.Resolve(size), To.Resolve(size), Progress);
    }

    // A value snapshot, independent of the mutable XAML configuration. Logical corner order
    // occupies the four CornerRadius slots; the outline factory performs the RTL mapping.
    private sealed record Logical(LogicalCorners Corners, bool Cut) : CornerShape
    {
        internal override bool IsCut => Cut;
        public override CornerRadius Resolve(Size size) => Corners.Resolve(size);
    }

    // CornerBasedShape.createOutline: each vertical pair is limited by the smaller extent.
    // Skia's subsequent round-rect fit still handles overlaps along horizontal edges.
    public static CornerRadius Normalize(CornerRadius corners, Size size)
    {
        // A template can publish its target before its first nonempty arrange.
        if (size.Width <= 0 || size.Height <= 0) return corners;
        var extent = (float)Math.Min(size.Width, size.Height);
        var (tl, bl) = FitSide((float)corners.TopLeft, (float)corners.BottomLeft, extent);
        var (tr, br) = FitSide((float)corners.TopRight, (float)corners.BottomRight, extent);
        return new(tl, tr, br, bl);
    }

    internal static (float Top, float Bottom) FitSide(float top, float bottom, float extent)
    {
        // A spring can cross zero between two valid endpoints. Core rejects
        // that outline. Bound only the painted corners, before sharing space
        // with the other corner. The animation keeps its position and velocity.
        top = MathF.Max(0, top);
        bottom = MathF.Max(0, bottom);
        if (top + bottom <= extent) return (top, bottom);
        var scale = extent / (top + bottom);
        return (top * scale, bottom * scale);
    }
}
