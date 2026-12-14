// LineHeightStyle.kt and TypographyTokens.kt at the fixed Compose baseline. Apache-2.0.
namespace Material3Expressive.Foundation.Typography;

/// <summary>Edges where the font's own metrics replace extra space from the line height.</summary>
[Flags]
public enum LineHeightTrim
{
    None = 0,
    FirstLineTop = 1,
    LastLineBottom = 2,
    Both = FirstLineTop | LastLineBottom
}

/// <summary>How to distribute a specified line height. Unspecified line heights use natural metrics.</summary>
public sealed record LineHeightStyle
{
    /// <summary>Use the natural ascent to descent ratio.</summary>
    public const float Proportional = -1f;

    /// <summary>Fraction above the text. Top is 0, center is 0.5, bottom is 1, proportional is -1.</summary>
    public float TopRatio
    {
        get;
        init => field = value is Proportional or (>= 0 and <= 1)
            ? value : throw new ArgumentOutOfRangeException(nameof(value));
    } = Proportional;

    public LineHeightTrim Trim
    {
        get;
        init => field = (value & ~LineHeightTrim.Both) == 0
            ? value : throw new ArgumentOutOfRangeException(nameof(value));
    } = LineHeightTrim.Both;

    /// <summary>Standalone Compose text uses proportional spacing with both outer edges trimmed.</summary>
    public static LineHeightStyle Default { get; } = new();

    /// <summary>Material typography roles center the text without trimming.</summary>
    public static LineHeightStyle Material { get; } = new() { TopRatio = .5f, Trim = LineHeightTrim.None };
}
