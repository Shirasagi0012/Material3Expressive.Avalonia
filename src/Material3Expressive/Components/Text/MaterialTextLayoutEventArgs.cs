// TextLayoutResult.kt and SkikoParagraph.nonAndroid.kt, pinned Compose baseline.
// Copyright The Android Open Source Project. Licensed under Apache-2.0.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input.TextInput;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Media.TextFormatting.Unicode;
using Material3Expressive.Foundation.Typography;

namespace Material3Expressive.Components;

/// <summary>Final paragraph measure in content-local DIP. Offsets are UTF-16. Use methods only inside the callback.</summary>
public sealed class MaterialTextLayoutEventArgs : EventArgs
{
    private readonly ParagraphLine[]? _lines;
    private readonly double _paragraphWidth;
    private readonly string? _text;
    private readonly TextAlignment? _alignment;
    private readonly double _scale, _linkOffset;
    private readonly Typeface _typeface;
    private readonly double _fontSize, _lineHeight;
    private readonly LineHeightStyle _lineStyle = LineHeightStyle.Default;
    private List<GraphemeBounds>?[]? _glyphs;
    private double[]? _nativeTops;

    internal MaterialTextLayoutEventArgs(TextBlock block, Size size, ParagraphLine[]? lines, double linkOffset = 0, bool measuring = false)
        : this(block.TextLayout, size, block.FlowDirection, lines)
    {
        _text = (block.Inlines is { Count: > 0 } inlines ? inlines.Text : block.Text) ?? string.Empty;
        TextLength = _text.Length;
        _scale = LayoutHelper.GetLayoutScale(block);
        // The native layout can still have the incoming maximum (even infinity)
        // during measure. Align the final measured paragraph, as on arrange.
        _alignment = measuring ? block.TextAlignment : null;
        _paragraphWidth = measuring ? size.Width : Layout.MaxWidth;
        _linkOffset = linkOffset;
        _typeface = new Typeface(block.FontFamily, block.FontStyle, block.FontWeight, block.FontStretch);
        _fontSize = block.FontSize;
        _lineHeight = block.LineHeight;
        if (block is MaterialTextBlock material)
        {
            if (lines is not null) _paragraphWidth = material.ParagraphWidth(_paragraphWidth, _scale);
            _lineStyle = material.LineStyle;
            if (lines is not null)
                DidOverflowWidth = (float)(Layout.Width * _scale) > (float)(size.Width * _scale);
        }
        DidOverflowHeight |= OmitsText(Layout.TextLines.LastOrDefault(), TextLength);
    }

    internal MaterialTextLayoutEventArgs(TextLayout layout, Size size, FlowDirection direction, ParagraphLine[]? lines = null)
    {
        Layout = layout;
        Size = size;
        ParagraphDirection = direction;
        _lines = lines;
        LineCount = layout.TextLines.Count;
        if (LineCount == 0) return;
        var last = layout.TextLines[^1];
        TextLength = last.FirstTextSourceIndex + last.Length;
        FirstBaseline = GetLineBaseline(0);
        LastBaseline = GetLineBaseline(LineCount - 1);
        IsLastLineEllipsized = last.HasCollapsed;
        DidOverflowWidth = layout.Width > size.Width;
        DidOverflowHeight = (lines is null ? layout.Height : lines[^1].Bottom) > size.Height;
    }

    /// <summary>Avalonia owns this native instance and may dispose it on its next layout pass.</summary>
    public TextLayout Layout { get; }
    public Size Size { get; }
    public int LineCount { get; }
    public int TextLength { get; }
    public FlowDirection ParagraphDirection { get; }
    public double FirstBaseline { get; }
    public double LastBaseline { get; }
    public bool IsLastLineEllipsized { get; }
    public bool DidOverflowWidth { get; }
    public bool DidOverflowHeight { get; }
    public bool HasVisualOverflow => DidOverflowWidth || DidOverflowHeight;

    // A collapsed line can retain the full source length. A clipped line can omit later
    // paragraphs without adding any ellipsis. Both count as hidden text for fitting.
    internal static bool OmitsText(TextLine? last, int length) =>
        last is not null && (last.HasCollapsed || last.FirstTextSourceIndex + last.Length < length);

    public int GetLineStart(int lineIndex) => Layout.TextLines[lineIndex].FirstTextSourceIndex;

    /// <summary>Excludes the hard line break. A visible end also excludes trailing spaces and the synthetic ellipsis.</summary>
    public int GetLineEnd(int lineIndex, bool visibleEnd = false)
    {
        var line = Layout.TextLines[lineIndex];
        var end = line.FirstTextSourceIndex + line.Length - line.NewLineLength;
        if (visibleEnd)
        {
            end = VisibleLimit(line);
            if (_text is null) return Math.Min(end, line.FirstTextSourceIndex + line.Length - line.TrailingWhitespaceLength);
            while (end > line.FirstTextSourceIndex && char.IsWhiteSpace(_text[end - 1])) end--;
        }
        return Math.Min(end, TextLength);
    }

    private int VisibleLimit(TextLine line)
    {
        // Collapsed runs include a synthetic symbol and the line can retain the entire original length.
        var length = line.HasCollapsed ? Math.Max(0, line.TextRuns.Sum(r => r.Length) - 1) : line.Length - line.NewLineLength;
        return Math.Min(TextLength, line.FirstTextSourceIndex + length);
    }

    public int GetLineForOffset(int offset) => Layout.GetLineIndexFromCharacterIndex(offset, trailingEdge: false);

    public int GetLineForVerticalPosition(double y)
    {
        var low = 0;
        var high = LineCount - 1;
        while (low < high)
        {
            var mid = low + (high - low) / 2;
            if (y < Metrics(mid).Bottom) high = mid;
            else low = mid + 1;
        }
        return low;
    }

    public double GetLineBaseline(int lineIndex)
    {
        var box = Metrics(lineIndex);
        return box.Top + box.Baseline;
    }

    // SkParagraph floors the public line edges in physical pixels. Glyph and cursor queries
    // use the unrounded ascent instead. Native lines already supply their final height.
    public Rect GetLineBounds(int lineIndex)
    {
        var line = Layout.TextLines[lineIndex];
        var box = Metrics(lineIndex);
        var left = line.Start + Shift(line) + (ParagraphDirection == FlowDirection.RightToLeft
            ? line.WidthIncludingTrailingWhitespace - line.Width : 0);
        if (_lines is null) return new(left, box.Top, line.Width, box.Height);
        var (top, bottom) = box.LineEdges(_scale);
        return new(left, top, line.Width, bottom - top);
    }

    private ParagraphLine Metrics(int index)
    {
        if (_lines is not null) return _lines[index];
        var line = Layout.TextLines[index];
        if (index != 0 && _nativeTops is null)
        {
            _nativeTops = new double[LineCount];
            for (var i = 1; i < LineCount; i++)
                _nativeTops[i] = _nativeTops[i - 1] + Layout.TextLines[i - 1].Height;
        }
        var top = _nativeTops?[index] ?? 0;
        return new(top, top, line.Height, line.Baseline, line.Baseline, line.Baseline, line.Height - line.Baseline);
    }

    private Rect SpanBounds(int lineIndex)
    {
        var box = Metrics(lineIndex);
        return new(0, box.Top + box.Baseline - box.Ascent, 0, box.Ascent + box.Descent);
    }

    private double Shift(TextLine line)
    {
        var shift = _lines is null ? 0 : GlyphSpacing.LineShift(line, Layout.LetterSpacing, _paragraphWidth, _scale);
        if (_alignment is null) return shift;
        var rtl = ParagraphDirection == FlowDirection.RightToLeft;
        var x = _alignment switch
        {
            TextAlignment.Center => (Size.Width - line.Width) / 2 - (rtl ? line.WidthIncludingTrailingWhitespace - line.Width : 0),
            TextAlignment.Right => Size.Width - line.WidthIncludingTrailingWhitespace,
            TextAlignment.Start or TextAlignment.Justify when rtl => Size.Width - line.WidthIncludingTrailingWhitespace,
            TextAlignment.End when !rtl => Size.Width - line.WidthIncludingTrailingWhitespace,
            TextAlignment.DetectFromContent when (line.TextLineBreak?.FlowDirection ?? ParagraphDirection) == FlowDirection.RightToLeft
                => Size.Width - line.WidthIncludingTrailingWhitespace,
            _ => 0
        };
        return Math.Max(0, x) - line.Start + shift;
    }

    private List<GraphemeBounds> Glyphs(int index)
    {
        _glyphs ??= new List<GraphemeBounds>?[LineCount];
        var line = Layout.TextLines[index];
        return _glyphs[index] ??= GraphemeBounds.Read(line, _text, VisibleLimit(line));
    }

    public int GetOffsetForPosition(Point position)
    {
        var index = GetLineForVerticalPosition(position.Y);
        var line = Layout.TextLines[index];
        var x = position.X - Shift(line);
        foreach (var glyph in Glyphs(index))
        {
            if (x < glyph.Left || x >= glyph.Right) continue;
            return glyph.Hit(x, ParagraphDirection);
        }
        var hit = line.GetCharacterHitFromDistance(x);
        return Math.Clamp(hit.FirstCharacterIndex + hit.TrailingLength, line.FirstTextSourceIndex, VisibleLimit(line));
    }

    /// <summary>Returns visible rectangles for [start, end), excluding incomplete graphemes.</summary>
    public IReadOnlyList<Rect> GetRangeBounds(int start, int end)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(start);
        ArgumentOutOfRangeException.ThrowIfLessThan(end, start);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(end, TextLength);
        return Ranges(start, end, link: false);
    }

    internal IReadOnlyList<Rect> GetLinkBounds(int start, int end) => Ranges(start, end, link: true);

    private List<Rect> Ranges(int start, int end, bool link)
    {
        var result = new List<Rect>();
        if (start == end || LineCount == 0) return result;
        for (var i = GetLineForOffset(start); i < LineCount && GetLineStart(i) < end; i++)
        {
            var box = Metrics(i);
            var top = link ? box.Top + _linkOffset : box.Top + box.Baseline - box.Ascent;
            var height = link ? box.Height : box.Ascent + box.Descent;
            GraphemeBounds.AppendRanges(result, Glyphs(i), start, end, Shift(Layout.TextLines[i]), top, height);
        }
        return result;
    }

    public Rect GetBoundingBox(int offset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(offset, TextLength);
        var index = GetLineForOffset(offset);
        var line = Layout.TextLines[index];
        var box = SpanBounds(index);
        var glyphs = Glyphs(index);
        // SkikoParagraph expands forward to the next complete grapheme, then searches backward.
        var i = Find(glyphs, offset);
        if (glyphs.Count == 0 || offset >= VisibleLimit(line)) return box.WithX(GetHorizontalPosition(offset));
        var glyph = glyphs[Math.Min(i, glyphs.Count - 1)];
        if (_lines is not null && glyph.Run is { } run)
        {
            var m = SkiaTypefaceMetrics.For(run.ShapedBuffer.GlyphTypeface);
            var scale = (float)_scale;
            var (ascent, descent) = ParagraphLine.MeasureRun(m, (float)run.ShapedBuffer.FontRenderingEmSize * scale,
                (float)_lineHeight * scale, _lineStyle, index == 0, index == LineCount - 1);
            box = new(0, GetLineBaseline(index) - ascent / scale, 0, (double)ascent / scale + descent / scale);
        }
        return new(glyph.Left + Shift(line), box.Top, glyph.Right - glyph.Left, box.Height);
    }

    private static int Find(List<GraphemeBounds> glyphs, int offset)
    {
        var lo = 0;
        var hi = glyphs.Count;
        while (lo < hi)
        {
            var mid = lo + (hi - lo) / 2;
            if (glyphs[mid].Start < offset) lo = mid + 1;
            else hi = mid;
        }
        return lo;
    }

    public FlowDirection GetBidiRunDirection(int offset)
    {
        ValidateOffset(offset);
        var glyphs = Glyphs(GetLineForOffset(offset));
        var i = Find(glyphs, offset);
        return i < glyphs.Count ? glyphs[i].Direction : FlowDirection.LeftToRight;
    }

    public double GetHorizontalPosition(int offset, bool usePrimaryDirection = true)
    {
        ValidateOffset(offset);
        var index = GetLineForOffset(offset);
        var line = Layout.TextLines[index];
        var glyphs = Glyphs(index);
        var i = Find(glyphs, offset);
        var shift = Shift(line);
        if (glyphs.Count == 0) return line.Start + shift;
        if (i == glyphs.Count) return glyphs[^1].Trailing + shift;
        var next = glyphs[i];
        if (i > 0 && usePrimaryDirection && glyphs[i - 1].Direction != next.Direction &&
            glyphs[i - 1].Direction != ParagraphDirection) return glyphs[i - 1].Trailing + shift;
        return next.Leading + shift;
    }

    public Rect GetCursorRect(int offset)
    {
        var x = GetHorizontalPosition(offset);
        var index = GetLineForOffset(offset);
        var box = SpanBounds(index);
        if (_lines is not null && offset == TextLength && offset - 1 == GetLineStart(index))
        {
            var metrics = SkiaTypefaceMetrics.For(_typeface.GlyphTypeface);
            if (metrics.Ascent > 0)
            {
                var baseline = GetLineBaseline(index);
                var top = Math.Max(box.Top, baseline - metrics.Ascent * _fontSize);
                return new(x, top, 0, Math.Min(box.Bottom, baseline + metrics.Descent * _fontSize) - top);
            }
        }
        return box.WithX(x);
    }

    public TextSelection GetWordBoundary(int offset)
    {
        ValidateOffset(offset);
        // Never inspect an editor's source. Only rendered glyph runs are available on a secure layout.
        var text = _text ?? string.Concat(Layout.TextLines.SelectMany(l => l.TextRuns).Select(r => r.Text.ToString()));
        if (offset >= text.Length || char.IsWhiteSpace(text[offset]))
        {
            if (offset == 0 || offset > text.Length || char.IsWhiteSpace(text[offset - 1])) return new(offset, offset);
            offset--;
        }
        var words = new WordBreakEnumerator(text);
        while (words.MoveNext(out var word))
            if (offset < word.Offset + word.Length) return new(word.Offset, Math.Min(TextLength, word.Offset + word.Length));
        return new(offset, offset);
    }

    private void ValidateOffset(int offset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(offset, TextLength);
    }
}
