using Avalonia;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Material3Expressive.Foundation.Typography;

namespace Material3Expressive.Components;

internal sealed partial class SecureTextPresenter
{
    protected override Size MeasureOverride(Size availableSize)
    {
        var size = base.MeasureOverride(availableSize);
        // BasicTextField bounds the measured text box to the first line bottom.
        // Keep the natural paragraph intact for shaping and baseline queries.
        return TextFieldLineLimits.FitsSingleLine(TemplatedParent) && SingleLineViewportHeight() is { } height
            ? size.WithHeight(height)
            : size;
    }

    // Skiko uses the empty paragraph's alphabetic baseline and the font's unshaped descent.
    private double? SingleLineViewportHeight()
    {
        var scale = (float)LayoutHelper.GetLayoutScale(this);
        var lines = TextLayout.TextLines;
        if (lines is [EditorTextLine { MeasuredLine: { } box }, ..])
            return box.LineEdges(scale).Bottom;
        var face = new Typeface(FontFamily, FontStyle, FontWeight, FontStretch);
        if (!IsDisplayEmpty)
        {
            // ParagraphImpl's single-run fast path excludes whitespace, fallback and line breaks.
            // Leave decorated/mixed runs to the native editor rather than measuring them as one face.
            if (lines.Count != 1) return null;
            ShapedTextRun? shaped = null;
            foreach (var run in lines[0].TextRuns)
            {
                if (run is not ShapedTextRun glyphs) continue;
                if (shaped is not null || glyphs.ShapedBuffer.GlyphTypeface != face.GlyphTypeface ||
                    glyphs.ShapedBuffer.FontRenderingEmSize != FontSize) return null;
                foreach (var ch in glyphs.Text.Span)
                    if (char.IsWhiteSpace(ch)) return null;
                shaped = glyphs;
            }
            if (shaped is null) return null;
        }
        var measured = ParagraphLine.Measure(lines, face, FontSize, LineHeight,
            LineHeightStyle.Material, scale, IsDisplayEmpty);
        return measured?[0].LineEdges(scale).Bottom;
    }
}
