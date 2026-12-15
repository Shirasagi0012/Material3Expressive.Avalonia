using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Material3Expressive.Foundation.Typography;
using Xunit;

namespace Material3Expressive.Tests;

public class SkiaTypefaceMetricsTests
{
    private static readonly Typeface Roboto = new(new FontFamily("avares://MaterialTypography.Roboto/Assets#Roboto"));

    [AvaloniaTheory]
    [InlineData(1.3)]
    [InlineData(4)]
    public void CenteredLinesCombineOnlyTheirOwnRunsWithTheRequestedFace(double scale)
    {
        // Mixed runs, primary only, then fallback only. A fallback can expand
        // either side of the line, including when no glyph used the primary face.
        using var layout = new TextLayout("12س12\n12\nس", Roboto, 12, Brushes.Black, lineHeight: 16);
        var primary = SkiaTypefaceMetrics.For(Roboto.GlyphTypeface);
        var intrinsic = (primary.Ascent + primary.Descent + primary.Leading) * 12 * scale;
        var adjustment = (intrinsic - Math.Round(intrinsic, MidpointRounding.AwayFromZero)) / 2;
        Assert.Equal(3, layout.TextLines.Count);
        Assert.True(layout.TextLines[0].TextRuns.OfType<ShapedTextRun>().Count() > 1);
        foreach (var line in layout.TextLines)
        {
            var metrics = line.TextRuns.OfType<ShapedTextRun>()
                .Select(run => SkiaTypefaceMetrics.For(run.ShapedBuffer.GlyphTypeface)).ToList();
            var measured = primary.TryMeasureCenteredLine(line, 12, 16, scale, out var height, out var baseline);
            if (primary.Ascent <= 0 || metrics.Any(m => m.Ascent <= 0))
            {
                Assert.False(measured);
                continue;
            }

            Assert.True(measured);
            // Each run shifts a 16 DIP box by its baseline's offset from center.
            // The requested face contributes a box adjusted for intrinsic rounding.
            double Offset(SkiaTypefaceMetrics m) => 6 * scale * (m.Ascent - m.Descent);
            var halfLeading = 6 * scale * primary.Leading;
            var top = Math.Max(Offset(primary) + adjustment, metrics.Max(Offset) + halfLeading);
            var bottom = Math.Max(-Offset(primary) + adjustment, -metrics.Min(Offset) + halfLeading);
            Assert.InRange(Math.Abs(height * scale - (16 * scale + top + bottom)), 0, .50001);
            Assert.InRange(Math.Abs(baseline * scale - (8 * scale + top)), 0, .50001);
            Assert.Equal(Math.Round(height * scale) / scale, height);
            Assert.Equal(Math.Round(baseline * scale) / scale, baseline);
        }
    }

    [AvaloniaFact]
    public void AutomaticHeightAndDifferentRenderingSizesKeepNativeMetrics()
    {
        using var layout = new TextLayout("12", Roboto, 12, Brushes.Black);
        var line = Assert.Single(layout.TextLines);
        var primary = SkiaTypefaceMetrics.For(Roboto.GlyphTypeface);
        Assert.False(primary.TryMeasureCenteredLine(line, 12, double.NaN, 4, out _, out _));
        Assert.False(primary.TryMeasureCenteredLine(line, 13, 16, 4, out _, out _));
    }
}
