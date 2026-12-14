using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace Material3Expressive.Foundation.Typography;

// SkikoParagraph and SkParagraph distinguish line metrics from the rounded
// baseline used for painting. Keep both and the source line top for hit testing.
internal readonly record struct ParagraphLine(double NativeTop, double Top, double Height, double Baseline, double DrawBaseline,
    double Ascent, double Descent)
{
    internal double Bottom => Top + Height;

    // SkikoParagraph publishes edges from the alphabetic baseline, floored in device pixels.
    internal (double Top, double Bottom) LineEdges(double scale) =>
        (Math.Floor((float)((Top + Baseline - Ascent) * scale)) / scale,
            Math.Floor((float)((Top + Baseline + Descent) * scale)) / scale);

    internal static ParagraphLine[]? Measure(IReadOnlyList<TextLine> lines, Typeface typeface, double fontSize,
        double lineHeight, bool centered, float scale, bool empty)
    {
        if (lines.Count == 0) return null;
        var requested = (float)lineHeight * scale;
        var boxes = new ParagraphLine[lines.Count];
        // SkParagraph seeds each untrimmed line with the paragraph's default
        // face. A fallback run can raise its ascent without lowering its descent.
        // The seed distributes leading from the rounded natural font height,
        // while actual shaped runs use their unrounded metrics.
        var defaultSize = (float)fontSize * scale;
        var primary = SkiaTypefaceMetrics.For(typeface.GlyphTypeface);
        var defaultA = (float)primary.Ascent * defaultSize;
        var defaultD = (float)primary.Descent * defaultSize;
        var centeredHeight = centered && requested > defaultSize && float.IsFinite(requested);
        var extra = centeredHeight
            ? (requested - MathF.Floor(defaultA + defaultD + (float)primary.Leading * defaultSize + .5f)) / 2
            : 0;

        double nativeTop = 0, top = 0;
        for (var i = 0; i < boxes.Length; i++)
        {
            var line = lines[i];
            var ascent = centeredHeight && defaultA > 0 ? defaultA + extra : 0;
            var descent = centeredHeight && defaultA > 0 ? defaultD + extra : 0;
            var found = false;
            foreach (var run in line.TextRuns)
            {
                if (run is ShapedTextRun glyphs)
                {
                    var buffer = glyphs.ShapedBuffer;
                    if (!Include(SkiaTypefaceMetrics.For(buffer.GlyphTypeface), (float)buffer.FontRenderingEmSize * scale))
                        return null;
                    found = true;
                }
                else if (run is DrawableTextRun) return null;
            }
            if (!found && !Include(primary, defaultSize)) return null;

            // SkParagraph copies the previous line after a final hard break. If
            // it was also the first line, its trimmed ascent governs both heights.
            // The second line still reports the untrimmed ascent in its metrics.
            var trailingCopy = i == 1 && boxes.Length == 2 && lines[0].NewLineLength > 0 && line.Length == 0;
            var heightAscent = trailingCopy ? boxes[0].Ascent * scale : ascent;
            var height = Math.Floor(heightAscent + descent + .5);
            // Empty paragraphs expose alphabeticBaseline without rounding.
            var baseline = empty ? defaultA + extra : (float)(height - descent);
            // SkParagraph draws at the rounded alphabetic baseline. Its public
            // line metric is rounded height minus descent, which can differ by a pixel.
            var drawBaseline = MathUtils.RoundToInt(ascent);
            boxes[i] = new ParagraphLine(nativeTop, top, height / scale, baseline / scale, drawBaseline / scale,
                ascent / scale, descent / scale);
            top += height / scale;
            nativeTop += line.Height;

            bool Include(SkiaTypefaceMetrics metrics, float size)
            {
                if (metrics.Ascent <= 0 || size <= 0) return false;
                var (runA, runD) = MeasureRun(metrics, size, requested, centered, i == 0, i == boxes.Length - 1);
                ascent = Math.Max(ascent, runA);
                descent = Math.Max(descent, runD);
                return true;
            }
        }
        return boxes;
    }

    internal static (float Ascent, float Descent) MeasureRun(SkiaTypefaceMetrics metrics, float size,
        float requested, bool centered, bool first, bool last)
    {
        var a = (float)metrics.Ascent * size;
        var d = (float)metrics.Descent * size;
        var leading = (float)metrics.Leading * size;
        var naturalA = a + leading / 2;
        var naturalD = d + leading / 2;
        var hasHeight = requested > 0 && float.IsFinite(requested);
        var trim = !centered || !hasHeight || requested <= size;
        float runA = naturalA, runD = naturalD;
        if (hasHeight)
        {
            var h = requested / size * size;
            if (centered)
            {
                var half = (h - a - d) / 2;
                runA = a + half;
                runD = d + half;
            }
            else
            {
                var multiplier = h / (a + d);
                runA = a * multiplier;
                runD = d * multiplier;
            }
        }
        return (trim && first ? naturalA : runA, trim && last ? naturalD : runD);
    }
}
