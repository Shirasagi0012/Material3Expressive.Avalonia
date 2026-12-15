// Material3 TimePicker.kt, SkParagraph ParagraphImpl.cpp and Run.cpp.
// Pinned Core 81dc27113bb0, JetBrains/skia 6416302ae5e6.
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Media.TextFormatting.Unicode;
using Material3Expressive.Foundation.Typography;

namespace Material3Expressive.Components;

// SupportingText uses BodySmall. SkParagraph skips tracking in cursive script runs,
// while Avalonia's HarfBuzz shaper adds the paragraph spacing to every glyph.
internal sealed class TimeInputSupportingText : MaterialTextBlock
{
    // BodySmall reserves two whole lines regardless of the fallback runs in the hint.
    public TimeInputSupportingText() => MaterialText.SetLineHeightStyle(this, LineHeightStyle.Material);

    private (double Height, double[] Origins)? _paragraph;
    internal new double ParagraphHeight
    {
        get
        {
            var layout = TextLayout;
            return _paragraph?.Height ?? layout.Height;
        }
    }

    protected override TextLayout CreateTextLayout(string? text)
    {
        _paragraph = null;
        if (string.IsNullOrEmpty(text) || LineSpacing != 0 || Padding != default || Inlines is { Count: > 0 } ||
            text.AsSpan().IndexOfAny("\0\t\r\n\v\f\u0085\u2028\u2029") >= 0)
            return base.CreateTextLayout(text);

        var face = new Typeface(FontFamily, FontStyle, FontWeight, FontStretch);
        var layout = text.EnumerateRunes().Any(r => IsCursive(new Codepoint((uint)r.Value).Script))
            ? LayoutCursiveText(text, face)
            : base.CreateTextLayout(text);

        // A fallback can increase one line's ascent without changing the others.
        // The declared line height still sets the two-line minimum independently.
        var primary = face.GlyphTypeface;
        var lines = layout.TextLines;
        if (!lines.Any(line => line.TextRuns.Any(run => run is ShapedTextRun shaped &&
                shaped.ShapedBuffer.GlyphTypeface != primary)))
            return layout;
        var metrics = SkiaTypefaceMetrics.For(primary);
        var scale = LayoutHelper.GetLayoutScale(this);
        var origins = new double[lines.Count];
        double top = 0;
        for (var i = 0; i < lines.Count; i++)
        {
            if (!metrics.TryMeasureCenteredLine(lines[i], FontSize, LineHeight, scale, out var height, out var baseline))
                return layout;
            origins[i] = top + baseline - lines[i].Baseline;
            top += height;
        }
        _paragraph = (top, origins);
        return layout;
    }

    private protected override Size MeasureParagraph(Size availableSize)
    {
        var size = base.MeasureParagraph(availableSize);
        return _paragraph is { } paragraph ? size.WithHeight(paragraph.Height) : size;
    }

    protected override void RenderTextLayout(DrawingContext context, Point origin)
    {
        var layout = TextLayout;
        if (_paragraph is not { } paragraph)
        {
            base.RenderTextLayout(context, origin);
            return;
        }
        for (var i = 0; i < layout.TextLines.Count; i++)
            layout.TextLines[i].Draw(context, new Point(origin.X, origin.Y + paragraph.Origins[i]));
    }

    private TextLayout LayoutCursiveText(string text, Typeface face)
    {
        // TimeInputImpl puts these paragraphs in an LTR row. Use its actual
        // layout direction, including when a fallback font shapes Arabic words.
        var properties = new GenericTextRunProperties(face, FontSize, TextDecorations, Foreground, fontFeatures: FontFeatures);
        var unspaced = new GenericTextParagraphProperties(FlowDirection, TextAlignment.Left, true, false,
            properties, TextWrapping.NoWrap, LineHeight, 0, 0);
        using var shaped = new TextLayout(new LabelSource(text, properties), unspaced);
        var paragraph = new GenericTextParagraphProperties(FlowDirection, IsMeasureValid ? TextAlignment : TextAlignment.Left,
            true, false, properties, TextWrapping, LineHeight, 0, LetterSpacing);
        var size = GetMaxSizeFromConstraint();
        return new TextLayout(new SpacedRuns(text, shaped, LetterSpacing), paragraph, TextTrimming,
            size.Width, size.Height, MaxLines);
    }

    // Reconsider the primary font for punctuation after a fallback word.
    private sealed class LabelSource(string text, TextRunProperties properties) : ITextSource
    {
        public TextRun? GetTextRun(int index)
        {
            if (index >= text.Length) return null;
            var end = index + 1;
            while (end < text.Length && !char.IsPunctuation(text, end)) end++;
            return new TextCharacters(text.AsMemory(index, end - index), properties);
        }
    }

    // JetBrains/skia 6416302a, Run::isCursiveScript.
    private static bool IsCursive(Script script) => script is Script.Arabic or Script.HanifiRohingya or
        Script.Mandaic or Script.Mongolian or Script.Nko or Script.PhagsPa or Script.Syriac;

    private sealed class SpacedRuns : ITextSource
    {
        private sealed record Run(ReadOnlyMemory<char> Text, GlyphInfo[] Glyphs, GlyphTypeface Face,
            double Size, sbyte Level, TextRunProperties Properties);
        private readonly Dictionary<int, Run> _runs = [];

        internal SpacedRuns(string text, TextLayout shaped, double spacing)
        {
            // The formatter returns visual order. Recover source order and retain
            // independent glyph data before disposing the temporary layout.
            foreach (var run in shaped.TextLines.Single().TextRuns.OfType<ShapedTextRun>())
            {
                if (!MemoryMarshal.TryGetString(run.Text, out var source, out var start, out _) ||
                    !ReferenceEquals(source, text) || run.Text.IsEmpty)
                    throw new InvalidOperationException("Expected a run from the original time label.");
                var buffer = run.ShapedBuffer;
                _runs.Add(start, new Run(run.Text, buffer.ToArray(), buffer.GlyphTypeface,
                    buffer.FontRenderingEmSize, run.BidiLevel, run.Properties));
            }

            // SkUnicodeHbScriptRunIterator groups Common and Inherited characters
            // with the preceding script or, at a region's start, the next one.
            // A font fallback is not a BiDi boundary.
            var scripts = new Script[text.Length];
            for (var start = 0; start < text.Length;)
            {
                var level = _runs[start].Level;
                var end = start;
                while (end < text.Length && _runs[end].Level == level) end += _runs[end].Text.Length;
                var script = Script.Common;
                for (var i = start; i < end;)
                {
                    var next = Codepoint.ReadAt(text, i, out var count).Script;
                    if (next is not (Script.Common or Script.Inherited))
                    {
                        if (script == Script.Common) scripts.AsSpan(start, i - start).Fill(next);
                        script = next;
                    }
                    scripts.AsSpan(i, count).Fill(script);
                    i += count;
                }
                start = end;
            }

            foreach (var (start, run) in _runs)
            {
                var first = run.Glyphs.Length == 0 ? 0 : run.Glyphs.Min(g => g.GlyphCluster);
                for (var i = 0; i < run.Glyphs.Length; i++)
                {
                    var glyph = run.Glyphs[i];
                    var cluster = start + glyph.GlyphCluster - first;
                    var advance = glyph.GlyphAdvance + (IsCursive(scripts[cluster]) ? 0 : spacing);
                    run.Glyphs[i] = new GlyphInfo(glyph.GlyphIndex, cluster, advance, glyph.GlyphOffset);
                }
            }
        }

        public TextRun? GetTextRun(int index)
        {
            if (!_runs.TryGetValue(index, out var run)) return null;
            var buffer = new ShapedBuffer(run.Text, run.Glyphs.Length, run.Face, run.Size, run.Level);
            for (var i = 0; i < run.Glyphs.Length; i++) buffer[i] = run.Glyphs[i];
            return new ShapedTextRun(buffer, run.Properties);
        }
    }
}
