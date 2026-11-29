// AndroidX foundation/text/TextAutoSize.kt, fixed f3ed195f0c9e. Apache-2.0.
namespace Material3Expressive.Components;

/// <summary>Selects a base font size using equally spaced absolute or relative values or a custom layout policy.</summary>
public sealed record TextAutoSize
{
    public TextFontSize MinFontSize { get; init => field = Positive(value); } = 12;
    public TextFontSize MaxFontSize { get; init => field = Positive(value); } = 112;
    public TextFontSize StepSize
    {
        get;
        init => field = float.IsFinite((float)value.Value) && (value.IsEm ? value.Value > 0 : value.Value >= 0.0001) ? value : throw new ArgumentOutOfRangeException(nameof(value));
    } = 0.25;

    internal Func<TextAutoSizeLayoutScope, double>? Selector { get; private init; }

    /// <summary>Use a synchronous policy that can try multiple layouts of the current text.</summary>
    public static TextAutoSize Custom(Func<TextAutoSizeLayoutScope, double> getFontSize) =>
        new() { Selector = getFontSize ?? throw new ArgumentNullException(nameof(getFontSize)) };

    internal bool UsesReferenceSize => Selector is not null || MinFontSize.IsEm || MaxFontSize.IsEm || StepSize.IsEm;

    private static TextFontSize Positive(TextFontSize value) => float.IsFinite((float)value.Value) && (float)value.Value > 0
        ? value : throw new ArgumentOutOfRangeException(nameof(value));

    internal float Fit(float scale, Func<float, bool> fits, float referenceSize = 1)
    {
        var largest = MaxFontSize.ToPixels(scale, referenceSize);
        var smallest = MinFontSize.ToPixels(scale, referenceSize);
        if (MinFontSize.IsEm == MaxFontSize.IsEm) smallest = MathF.Min(smallest, largest);
        var step = StepSize.ToPixels(scale, referenceSize);
        if (!float.IsFinite(largest) || !float.IsFinite(smallest) || !float.IsFinite(step) || step <= 0)
            throw new ArgumentOutOfRangeException(nameof(scale), "The scaled font bounds and step must fit a finite layout coordinate.");
        var min = smallest;
        var max = largest;
        while (max - min >= step)
        {
            var middle = (min + max) / 2;
            if (!float.IsFinite(middle)) middle = min + (max - min) / 2;
            if (middle == min || middle == max) break;
            if (fits(middle / scale)) min = middle;
            else max = middle;
        }
        var current = MathF.Floor((min - smallest) / step) * step + smallest;
        var next = current + step;
        if (next <= largest && fits(next / scale)) current = next;
        return current / scale;
    }
}
