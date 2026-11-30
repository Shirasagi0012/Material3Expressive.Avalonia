using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using Avalonia.Controls.Presenters;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Fonts;
using Avalonia.Media.TextFormatting;
using SkiaSharp;

namespace Material3Expressive.Components;

// After text layout BasicTextField uses the first line's bottom as its single-line viewport.
// Skiko uses the empty paragraph's alphabetic baseline and the font's unshaped descent.
internal sealed record SearchInputLineMetrics(double Ascent, double Descent, double Leading)
{
    private static readonly ConditionalWeakTable<GlyphTypeface, SearchInputLineMetrics> Cache = new();

    internal static double? FirstLineHeight(SearchBarInputField field, TextPresenter presenter)
    {
        var projected = field.OutputTransformation is not null && (field.PasswordChar == default || field.RevealPassword);
        var empty = projected && presenter is SecureTextPresenter editor ? editor.DisplayedText.Length == 0
            : string.IsNullOrEmpty(presenter.Text) && string.IsNullOrEmpty(presenter.PreeditText);
        var face = new Typeface(presenter.FontFamily, presenter.FontStyle, presenter.FontWeight, presenter.FontStretch);
        if (!empty)
        {
            // ParagraphImpl's single-run fast path excludes whitespace, fallback and line breaks.
            // Leave decorated/mixed runs to the native editor rather than measuring them as one face.
            if (presenter.TextLayout.TextLines.Count != 1) return null;
            ShapedTextRun? shaped = null;
            foreach (var run in presenter.TextLayout.TextLines[0].TextRuns)
            {
                if (run is not ShapedTextRun glyphs) continue;
                if (shaped is not null || glyphs.ShapedBuffer.GlyphTypeface != face.GlyphTypeface ||
                    glyphs.ShapedBuffer.FontRenderingEmSize != presenter.FontSize) return null;
                foreach (var ch in glyphs.Text.Span)
                    if (char.IsWhiteSpace(ch)) return null;
                shaped = glyphs;
            }
            if (shaped is null) return null;
        }
        var metrics = Cache.GetValue(face.GlyphTypeface, Read);
        if (metrics.Ascent == 0) return null;
        var scale = LayoutHelper.GetLayoutScale(presenter);
        var size = (float)(presenter.FontSize * scale);
        var lineHeight = (float)(presenter.LineHeight * scale);
        var ascent = (float)metrics.Ascent * size;
        var descent = (float)metrics.Descent * size;
        var leading = (float)metrics.Leading * size;
        var intrinsic = ascent + descent + leading;
        var rounded = MathF.Floor(intrinsic + .5f);
        var hasHeight = lineHeight > 0 && float.IsFinite(lineHeight);
        if (empty)
        {
            var baseline = ascent + (hasHeight && lineHeight > size ? (lineHeight - rounded) / 2 : 0);
            return MathF.Floor(baseline + descent + (hasHeight ? (lineHeight - size) / 2 : 0)) / scale;
        }
        // SkParagraph combines the rounded reference line with the unrounded shaped run.
        // getLineMetrics reports the shaped descent, but derives its baseline from the combined line.
        var target = hasHeight ? lineHeight / size * size : intrinsic;
        var runExtra = (target - intrinsic + leading) / 2;
        var combinedExtra = hasHeight && lineHeight > size ? Math.Max((target - rounded) / 2, runExtra) : 0;
        var paragraphHeight = MathF.Floor(ascent + descent + Math.Max(leading, 0) + 2 * combinedExtra + .5f);
        var lineBaseline = paragraphHeight - (descent + combinedExtra);
        return MathF.Floor(lineBaseline + (descent + runExtra)) / scale;
    }

    private static SearchInputLineMetrics Read(GlyphTypeface glyph)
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
