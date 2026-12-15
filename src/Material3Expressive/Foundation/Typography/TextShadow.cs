using Avalonia;
using Avalonia.Media;

namespace Material3Expressive.Foundation.Typography;

/// <summary>Shadow of the displayed glyphs only. Offset and Gaussian sigma are in DIPs.</summary>
public sealed record TextShadow
{
    public static TextShadow None { get; } = new();

    public Color Color { get; init; } = Colors.Black;

    public Vector Offset
    {
        get;
        init => field = float.IsFinite((float)value.X) && float.IsFinite((float)value.Y)
            ? value : throw new ArgumentOutOfRangeException(nameof(Offset));
    }

    public double BlurRadius
    {
        get;
        init => field = double.IsFinite(value) && value is >= 0 and <= float.MaxValue / 4
            ? value : throw new ArgumentOutOfRangeException(nameof(BlurRadius));
    }

    // SpanStyle.kt nullSafeLerp and Shadow.kt. Missing endpoints fade in place.
    internal static TextShadow? Lerp(TextShadow? start, TextShadow? end, float progress)
    {
        if (start is null && end is null) return null;
        start ??= Transparent(end!);
        end ??= Transparent(start);
        return new TextShadow
        {
            Color = MathUtils.Lerp(start.Color, end.Color, progress),
            Offset = new Vector(MathUtils.Lerp((float)start.Offset.X, (float)end.Offset.X, progress),
                MathUtils.Lerp((float)start.Offset.Y, (float)end.Offset.Y, progress)),
            BlurRadius = MathUtils.Lerp((float)start.BlurRadius, (float)end.BlurRadius, progress),
        };

        static TextShadow Transparent(TextShadow shadow) =>
            shadow with { Color = Color.FromArgb(0, shadow.Color.R, shadow.Color.G, shadow.Color.B) };
    }

    // SkParagraph skips an unshifted, unblurred shadow regardless of its color.
    internal bool HasInk => Color.A != 0 && (Offset != default || BlurRadius > 0);
}
