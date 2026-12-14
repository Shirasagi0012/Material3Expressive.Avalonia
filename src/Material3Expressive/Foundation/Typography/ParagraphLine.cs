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
        double lineHeight, LineHeightStyle style, float scale, bool empty)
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
        if (primary.Ascent <= 0 || defaultSize <= 0) return null;
        var defaultA = (float)primary.Ascent * defaultSize;
        var defaultD = (float)primary.Descent * defaultSize;
        var hasHeight = requested > 0 && float.IsFinite(requested);
        var referenceHeight = MathF.Floor(defaultA + defaultD + (float)primary.Leading * defaultSize + .5f);
        var seed = hasHeight && referenceHeight > 0
            ? Distribute(defaultA, defaultD, referenceHeight, requested, style.TopRatio)
            : (Ascent: defaultA, Descent: defaultD);
        var trim = requested > defaultSize ? style.Trim : LineHeightTrim.Both;
        var firstAscent = 0f;
        double nativeTop = 0, top = 0;
        for (var i = 0; i < boxes.Length; i++)
        {
            var line = lines[i];
            var first = i == 0;
            var last = i == boxes.Length - 1;
            var trimTop = first && (trim & LineHeightTrim.FirstLineTop) != 0;
            var trimBottom = last && (trim & LineHeightTrim.LastLineBottom) != 0;
            var layoutA = trimTop ? defaultA : seed.Ascent;
            var layoutD = trimBottom ? defaultD : seed.Descent;
            var ascent = 0f;
            var descent = 0f;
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

            // Skiko exposes the run values with only the requested trims. For
            // heights <= font size SkParagraph forces both trims for layout only.
            if (hasHeight)
            {
                // SkikoParagraphBuilder.emptyLineMetrics works from the font
                // size, while SkParagraph calculates its layout from the face.
                if (empty) (ascent, descent) = Distribute(defaultA, defaultD, defaultSize, requested, style.TopRatio);
                if (first && (style.Trim & LineHeightTrim.FirstLineTop) != 0) ascent = defaultA;
                if (last && (style.Trim & LineHeightTrim.LastLineBottom) != 0) descent = defaultD;
            }

            // SkParagraph copies the previous line after a final hard break. If
            // it was also the first line, its trimmed ascent governs both heights.
            // The second line still reports the untrimmed ascent in its metrics.
            if (i == 1 && last && lines[0].NewLineLength > 0 && line.Length == 0)
                layoutA = firstAscent;
            if (first) firstAscent = layoutA;
            var height = Math.Floor((double)layoutA + layoutD + .5);
            var baseline = empty ? layoutA : (float)(height - layoutD);
            // SkParagraph draws at the rounded alphabetic baseline. Its public
            // line metric is rounded height minus descent, which can differ by a pixel.
            var drawBaseline = MathUtils.RoundToInt(layoutA);
            boxes[i] = new ParagraphLine(nativeTop, top, height / scale, baseline / scale, drawBaseline / scale,
                ascent / scale, descent / scale);
            top += height / scale;
            nativeTop += line.Height;

            bool Include(SkiaTypefaceMetrics metrics, float size)
            {
                if (metrics.Ascent <= 0 || size <= 0) return false;
                var (runA, runD) = MeasureRun(metrics, size, requested, style, false, false);
                ascent = Math.Max(ascent, runA);
                descent = Math.Max(descent, runD);
                if (!empty)
                {
                    var leading = (float)metrics.Leading * size / 2;
                    layoutA = Math.Max(layoutA, trimTop ? (float)metrics.Ascent * size + leading : runA);
                    layoutD = Math.Max(layoutD, trimBottom ? (float)metrics.Descent * size + leading : runD);
                }
                return true;
            }
        }
        return boxes;
    }

    internal static (float Ascent, float Descent) MeasureRun(SkiaTypefaceMetrics metrics, float size,
        float requested, LineHeightStyle style, bool first, bool last)
    {
        var a = (float)metrics.Ascent * size;
        var d = (float)metrics.Descent * size;
        var halfLeading = (float)metrics.Leading * size / 2;
        if (requested <= 0 || !float.IsFinite(requested)) return (a + halfLeading, d + halfLeading);
        var (runA, runD) = Distribute(a, d, a + d, requested / size * size, style.TopRatio);
        var trim = requested > size ? style.Trim : LineHeightTrim.Both;
        return (first && (trim & LineHeightTrim.FirstLineTop) != 0 ? a + halfLeading : runA,
            last && (trim & LineHeightTrim.LastLineBottom) != 0 ? d + halfLeading : runD);
    }

    private static (float Ascent, float Descent) Distribute(float a, float d, float height, float requested, float topRatio)
    {
        if (topRatio == LineHeightStyle.Proportional)
        {
            var multiplier = requested / height;
            return (a * multiplier, d * multiplier);
        }
        var extra = requested - height;
        return (a + extra * topRatio, d + extra * (1 - topRatio));
    }
}
