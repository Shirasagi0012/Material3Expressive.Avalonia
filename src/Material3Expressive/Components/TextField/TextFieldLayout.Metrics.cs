using Avalonia.Controls.Presenters;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Material3Expressive.Foundation.Typography;

namespace Material3Expressive.Components;

// After text layout BasicTextField uses the first line's bottom as its single-line viewport.
// Skiko uses the empty paragraph's alphabetic baseline and the font's unshaped descent.
internal sealed partial class TextFieldLayout
{
    private static double? SingleLineViewportHeight(TextPresenter presenter)
    {
        var scale = (float)LayoutHelper.GetLayoutScale(presenter);
        var lines = presenter.TextLayout.TextLines;
        if (lines is [EditorTextLine { MeasuredLine: { } box }, ..])
            return box.LineEdges(scale).Bottom;
        var empty = presenter is SecureTextPresenter editor ? editor.IsDisplayEmpty
            : string.IsNullOrEmpty(presenter.Text) && string.IsNullOrEmpty(presenter.PreeditText);
        var face = new Typeface(presenter.FontFamily, presenter.FontStyle, presenter.FontWeight, presenter.FontStretch);
        if (!empty)
        {
            // ParagraphImpl's single-run fast path excludes whitespace, fallback and line breaks.
            // Leave decorated/mixed runs to the native editor rather than measuring them as one face.
            if (lines.Count != 1) return null;
            ShapedTextRun? shaped = null;
            foreach (var run in lines[0].TextRuns)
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
        var measured = ParagraphLine.Measure(lines, face, presenter.FontSize, presenter.LineHeight,
            LineHeightStyle.Material, scale, empty);
        return measured?[0].LineEdges(scale).Bottom;
    }
}
