using System.Globalization;

namespace Material3Expressive.Components;

/// <summary>A text measurement in DIP, or a multiple of the paragraph font size.</summary>
public readonly record struct TextFontSize(double Value, bool IsEm = false)
{
    public static TextFontSize Em(double value) => new(value, true);
    public static implicit operator TextFontSize(double dip) => new(dip);

    public static TextFontSize Parse(string value)
    {
        var text = value.AsSpan().Trim();
        var em = text.EndsWith("em", StringComparison.OrdinalIgnoreCase);
        return new(double.Parse(em ? text[..^2] : text, NumberStyles.Float, CultureInfo.InvariantCulture), em);
    }

    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture) + (IsEm ? "em" : "");
    internal float ToPixels(float scale, float baseFontSize) =>
        IsEm ? baseFontSize * scale * (float)Value : (float)Value * scale;
}
