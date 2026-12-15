using Avalonia.Media.TextFormatting;
using Avalonia.Media.TextFormatting.Unicode;

namespace Material3Expressive.Foundation.Typography;

// SkParagraph Run::isCursiveScript, ParagraphImpl::buildClusterTable and TextLine::format.
internal static class GlyphSpacing
{
    private static bool Cursive(Script script) => script is Script.Arabic or Script.HanifiRohingya or
        Script.Mandaic or Script.Mongolian or Script.Nko or Script.PhagsPa or Script.Syriac;

    internal static bool NeedsAdjustment(ReadOnlySpan<char> text, double spacing)
    {
        if (spacing == 0) return text.IndexOf("\r\n") >= 0;
        for (var i = 0; i < text.Length;)
        {
            if (text[i] is '\n' or '\r' or '\u2028' or '\u2029') return true;
            if (text[i] < '\u0600') { i++; continue; }
            if (Cursive(Codepoint.ReadAt(text, i, out var count).Script)) return true;
            i += count;
        }
        return false;
    }

    private static bool IsCursive(IReadOnlyList<TextRun> runs, int index)
    {
        var run = (ShapedTextRun)runs[index];
        if (StrongScript(run) is { } script) return Cursive(script);
        // Font fallback can split a neutral space out of a script run.
        // Only borrow a script within this bidi level, in logical order.
        var previous = run.ShapedBuffer.IsLeftToRight ? -1 : 1;
        return Cursive(Neighbor(index + previous) ?? Neighbor(index - previous) ?? Script.Common);

        Script? Neighbor(int i) => (uint)i < runs.Count && runs[i] is ShapedTextRun other &&
            other.ShapedBuffer.BidiLevel == run.ShapedBuffer.BidiLevel ? StrongScript(other) : null;

        static Script? StrongScript(ShapedTextRun run)
        {
            var text = run.Text.Span;
            for (var i = 0; i < text.Length;)
            {
                var script = Codepoint.ReadAt(text, i, out var length).Script;
                if (script is not (Script.Common or Script.Inherited)) return script;
                i += length;
            }
            return null;
        }
    }

    // Shape each hard line at its absolute UTF-16 index. Line breaking takes
    // its own references to the corrected runs. Never edit a published layout.
    internal static void Prepare(TextRunCache cache, ITextSource source, TextParagraphProperties paragraph,
        int start = 0, int maxLines = 0)
    {
        for (var i = 0; maxLines == 0 || i < maxLines; i++)
        {
            using var line = TextFormatter.Current.FormatLine(source, start, double.PositiveInfinity, paragraph, null, cache);
            if (line is null || line.Length == 0) break;
            Adjust(line, paragraph.LetterSpacing);
            if (line.NewLineLength == 0 && line.TextLineBreak?.TextEndOfLine is null or TextEndOfParagraph) break;
            start += line.Length;
        }
    }

    private static void Adjust(TextLine line, double spacing)
    {
        for (var i = 0; i < line.TextRuns.Count; i++)
        {
            if (line.TextRuns[i] is not ShapedTextRun run) continue;
            var cursive = IsCursive(line.TextRuns, i);
            var buffer = run.ShapedBuffer;
            var text = run.Text.Span;
            var changed = false;
            for (var j = 0; j < buffer.Length; j++)
            {
                var glyph = buffer[j];
                var cluster = glyph.GlyphCluster;
                if ((uint)cluster >= text.Length || text[cluster] == '\t') continue;
                var advance = glyph.GlyphAdvance;
                if (text[cluster] is '\r' or '\n' or '\u2028' or '\u2029')
                {
                    // Avalonia treats CRLF as one logical break, with two invisible
                    // glyphs in one cluster. Skiko counts a space for CR, zero for LF.
                    advance = 0;
                    if (text[cluster..].StartsWith("\r\n") && j == (buffer.IsLeftToRight ? buffer.Length - 1 : 0) &&
                        buffer.GlyphTypeface.TryGetHorizontalGlyphAdvance(glyph.GlyphIndex, out var units))
                        advance = units * buffer.FontRenderingEmSize / buffer.GlyphTypeface.Metrics.DesignEmHeight + spacing;
                }
                else if (cursive) advance -= spacing;
                if (advance == glyph.GlyphAdvance) continue;
                buffer[j] = new(glyph.GlyphIndex, cluster, advance, glyph.GlyphOffset);
                changed = true;
            }
            // The buffer indexer evicts cluster metrics. The run has a separate bounds cache.
            if (changed) run.GlyphRun.GlyphInfos = buffer;
        }
    }

    // Formatting with spare width replaces the initial half-letter-spacing.
    internal static double LineShift(TextLine line, double spacing, double width, double scale)
    {
        if (spacing == 0 || line.Width == 0 || (float)(width * scale) > (float)(line.Width * scale)) return 0;
        for (var i = 0; i < line.TextRuns.Count; i++)
            if (line.TextRuns[i] is ShapedTextRun && !IsCursive(line.TextRuns, i)) return spacing / 2;
        return 0;
    }
}
