using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using Avalonia.Media;
using Avalonia.Media.Fonts;
using Avalonia.Media.TextFormatting;
using SkiaSharp;

namespace Material3Expressive.Foundation.Typography;

// Skia metrics in em units from the supplied face.
internal sealed record SkiaTypefaceMetrics(double Ascent, double Descent, double Leading)
{
    private static readonly ConditionalWeakTable<GlyphTypeface, SkiaTypefaceMetrics> Cache = new();

    internal static SkiaTypefaceMetrics For(GlyphTypeface face) => Cache.GetValue(face, Read);

    // SkParagraph (JetBrains/skia 6416302a), Center / Trim.None, uniform font size.
    // Start each line with the requested face, including lines shaped entirely by fallbacks.
    internal bool TryMeasureCenteredLine(TextLine line, double fontSize, double lineHeight, double scale,
        out double height, out double baseline)
    {
        height = baseline = 0;
        if (Ascent <= 0 || line.HasCollapsed || !double.IsFinite(lineHeight) || lineHeight <= fontSize)
            return false;

        // ParagraphImpl::computeEmptyMetrics rounds the intrinsic height before centering.
        var size = (float)fontSize * (float)scale;
        var target = (float)lineHeight * (float)scale / size * size;
        var ascent = (float)Ascent * size;
        var descent = (float)Descent * size;
        var leading = (float)Leading * size;
        var extra = (target - (float)Math.Round((double)descent + ascent + leading, MidpointRounding.AwayFromZero)) / 2;
        ascent += extra;
        descent += extra;
        leading = MathF.Max(leading, 0);

        // Run::calculateMetrics instead centers the unrounded metrics. Take the
        // largest ascent and descent independently across this line's actual runs.
        var runs = line.TextRuns;
        for (var i = 0; i < runs.Count; i++)
        {
            if (runs[i] is TextEndOfLine) continue;
            if (runs[i] is not ShapedTextRun run || run.ShapedBuffer.FontRenderingEmSize != fontSize)
                return false;
            var shaped = For(run.ShapedBuffer.GlyphTypeface);
            if (shaped.Ascent <= 0) return false;
            var halfLeading = (float)shaped.Leading * size / 2;
            var runAscent = (float)shaped.Ascent * size + halfLeading;
            var runDescent = (float)shaped.Descent * size + halfLeading;
            var runExtra = (target - (runDescent + runAscent)) / 2;
            ascent = MathF.Max(ascent, runAscent + runExtra);
            descent = MathF.Max(descent, runDescent + runExtra);
        }

        // Use Compose's Float inputs above, then the original Avalonia scale to
        // return whole pixels to layout without a second ceiling at e.g. 130%.
        baseline = MathF.Floor(leading / 2 + ascent + .5f) / scale;
        height = Math.Round((double)descent + ascent + leading, MidpointRounding.AwayFromZero) / scale;
        return true;
    }

    private static SkiaTypefaceMetrics Read(GlyphTypeface glyph)
    {
        var source = glyph.PlatformTypeface;
        // Reopening a variable font's default instance would discard its active metric variations.
        if (source.TryGetTable(OpenTypeTag.Parse("MVAR"), out _)) return new(0, 0, 0);
        if (!source.TryGetStream(out var stream)) return new(0, 0, 0);
        using (stream)
        using (var data = SKData.Create(stream))
        {
            if (data is null) return new(0, 0, 0);
            var bytes = data.AsSpan();
            var collection = bytes.StartsWith("ttcf"u8);
            var count = collection && bytes.Length >= 12 ? BinaryPrimitives.ReadUInt32BigEndian(bytes[8..]) : 1u;
            for (var index = 0; index < count && (!collection || index < (bytes.Length - 12) / 4); index++)
            {
                using var typeface = SKTypeface.FromData(data, index);
                if (typeface is null) continue;
                // The stream for a collection may contain multiple weights and families.
                if (collection && (!SameTable("name") || !SameTable("head"))) continue;
                var units = glyph.Metrics.DesignEmHeight;
                using var font = new SKFont(typeface, units);
                var m = font.Metrics;
                return new(-m.Ascent / units, m.Descent / units, m.Leading / units);

                bool SameTable(string tag)
                {
                    var key = OpenTypeTag.Parse(tag);
                    return source.TryGetTable(key, out var original) &&
                        original.Span.SequenceEqual(typeface.GetTableData((uint)key));
                }
            }
        }
        return new(0, 0, 0);
    }
}
