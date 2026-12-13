using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Utilities;
using Material3Expressive.Foundation.Typography;
using HB = HarfBuzzSharp;

namespace Material3Expressive.Components;

// A foreground boundary may fall inside a glyph that the native formatter shaped as
// one unit. Keep that exact shape and paint the intersecting glyphs for each color,
// as SkParagraph does in TextLine::iterateThroughSingleRunByStyles.
internal sealed class OutputGlyphPaint(string text, string? alternate, IBrush? foreground,
    IReadOnlyList<ValueSpan<TextRunProperties>> styles, ValueSpan<TextRunProperties>? selection,
    double lineHeight, bool singleShape, Func<bool>? measureFormattedShape)
{
    private static readonly Type? RetainedContext = typeof(DrawingContext).Assembly.GetType(
        "Avalonia.Rendering.Composition.Drawing.RenderDataDrawingContext");
    private readonly bool _hasInteriorSpace = text.AsSpan().TrimEnd().Contains(' ');
    private bool _singleShape = singleShape;
    private Func<bool>? _measureFormattedShape = measureFormattedShape;
    private readonly record struct Range(int Start, int End, IBrush? Brush);
    private readonly record struct Cluster(int Start, int End, int FirstGlyph, int LastGlyph, double Left, double Right);
    internal readonly record struct Slice(ShapedTextRun Run, double X, Rect? Clip, ISceneBrush? Drawing);

    internal Dictionary<ShapedTextRun, List<Slice>>? Prepare(TextLine line)
    {
        Dictionary<ShapedTextRun, List<Slice>>? paints = null;
        var face = line.TextRuns.OfType<ShapedTextRun>().FirstOrDefault();
        var wrapper = _hasInteriorSpace || face is not null && line.TextRuns.OfType<ShapedTextRun>().Any(other =>
            !ReferenceEquals(other.ShapedBuffer.GlyphTypeface, face.ShapedBuffer.GlyphTypeface) ||
            other.BidiLevel != face.BidiLevel);
        foreach (var item in line.TextRuns)
        {
            // The output presenter creates ordinary baseline-aligned text. For an unfamiliar
            // drawable use the native line rather than reproducing its alignment rules here.
            if (item is DrawableTextRun && item.Properties?.BaselineAlignment != BaselineAlignment.Baseline)
            {
                Release(paints);
                return null;
            }
            if (item is not ShapedTextRun run || run.ShapedBuffer.Length == 0 ||
                !MemoryMarshal.TryGetString(run.Text, out var source, out var start, out var length) ||
                !(ReferenceEquals(source, text) || ReferenceEquals(source, alternate)) || length == 0) continue;
            // Native selection foreground follows the presenter's shaped runs, even when
            // a programmatic selection endpoint is in the middle of a grapheme.
            if (selection is { } selected && start >= selected.Start && start < selected.Start + selected.Length &&
                ReferenceEquals(selected.Value.ForegroundBrush, run.Properties.ForegroundBrush)) continue;
            var ranges = Colors(start, start + length);
            if (ranges.Count == 1 && SameBrush(ranges[0].Brush, run.Properties.ForegroundBrush)) continue;
            // A non-solid application brush is anchored in the original glyph run's bounds.
            if (ranges.Any(range => range.Brush is not (ISolidColorBrush or null))) continue;
            if (!run.ShapedBuffer.IsLeftToRight) ranges.Reverse();
            var clusters = GetClusters(run, start, length);
            // A grapheme cluster may hide the source offset of a second combining mark.
            // Recover character clusters for paint only. Keep native caret and glyph geometry.
            if (ranges.Any(range => Ambiguous(range.Start) || Ambiguous(range.End)))
            {
                if (CharacterOffsets(run, start, length) is not { } offsets) continue;
                clusters = GetClusters(run, start, length, offsets);
            }
            var slices = new List<Slice>(ranges.Count);
            var cutsGlyph = ranges.Any(range => At(clusters, range.Start).Start != range.Start ||
                At(clusters, range.End - 1).End != range.End);
            var vertical = cutsGlyph ? VerticalClip(line, run, wrapper) : default;
            if (cutsGlyph && !vertical.HasValue) continue;
            foreach (var range in ranges)
            {
                var head = At(clusters, range.Start);
                var tail = At(clusters, range.End - 1);
                var rtl = !run.ShapedBuffer.IsLeftToRight;
                var left = rtl ? tail : head;
                var right = rtl ? head : tail;
                var buffer = run.ShapedBuffer;
                var first = left.FirstGlyph;
                var count = right.LastGlyph - first;
                var copy = new ShapedBuffer(run.Text.Slice(head.Start - start, tail.End - head.Start),
                    count, buffer.GlyphTypeface, buffer.FontRenderingEmSize, buffer.BidiLevel);
                for (var i = 0; i < count; i++) copy[i] = buffer[first + i];
                var p = run.Properties;
                var recolored = new ShapedTextRun(copy, new GenericTextRunProperties(p.Typeface,
                    p.FontRenderingEmSize, p.TextDecorations, range.Brush, p.BackgroundBrush,
                    p.BaselineAlignment, p.CultureInfo, p.FontFeatures));

                Rect? clip = null;
                if (range.Start != head.Start || range.End != tail.End)
                {
                    var from = Edge(head, range.Start, rtl);
                    var to = Edge(tail, range.End, rtl);
                    clip = new Rect(Math.Min(from, to), vertical!.Value.Top,
                        Math.Abs(to - from), vertical.Value.Height);
                }
                ISceneBrush? drawing = null;
                if (clip.HasValue)
                {
                    // Record native glyphs and decorations once; the compositor command later
                    // replays this drawing under its hard clip without reshaping or rasterizing it.
                    var group = new DrawingGroup();
                    using (var recorder = group.Open()) recolored.Draw(recorder, new Point(left.Left, 0));
                    drawing = new DrawingBrush(group);
                }
                slices.Add(new(recolored, left.Left, clip, drawing));
            }
            (paints ??= []).Add(run, slices);

            bool Ambiguous(int offset)
            {
                var cluster = At(clusters, offset);
                return offset > cluster.Start && offset < cluster.End && cluster.LastGlyph - cluster.FirstGlyph > 1;
            }
        }
        return paints;
    }

    // Sorted, disjoint output colors. A scalar takes the color at its first UTF-16 unit.
    private List<Range> Colors(int start, int end)
    {
        List<Range> ranges = [];
        var position = start;
        // A formatted editor can have thousands of short runs. Start at the first
        // intersecting override even for wrapped or bidirectional lines.
        var lo = 0;
        var hi = styles.Count;
        while (lo < hi)
        {
            var mid = lo + (hi - lo) / 2;
            if (styles[mid].Start + styles[mid].Length <= start) lo = mid + 1;
            else hi = mid;
        }
        for (var i = lo; i < styles.Count; i++)
        {
            var span = styles[i];
            if (span.Start >= end) break;
            if (span.Start + span.Length <= position) continue;
            Append(span.Start, foreground);
            Append(span.Start + span.Length, span.Value.ForegroundBrush);
        }
        Append(end, foreground);
        return ranges;

        void Append(int boundary, IBrush? brush)
        {
            var next = Math.Min(boundary, end);
            if (next <= position) return;
            if (next < end && char.IsSurrogatePair(text[next - 1], text[next])) next++;
            if (ranges.Count > 0 && SameBrush(ranges[^1].Brush, brush))
                ranges[^1] = ranges[^1] with { End = next };
            else ranges.Add(new(position, next, brush));
            position = next;
        }
    }

    private static bool SameBrush(IBrush? left, IBrush? right) =>
        ReferenceEquals(left, right) || left is ISolidColorBrush a && right is ISolidColorBrush b &&
        a.Color == b.Color && a.Opacity == b.Opacity;

    private (double Top, double Height)? VerticalClip(TextLine line, ShapedTextRun run, bool wrapper)
    {
        var m = run.TextMetrics;
        var requested = lineHeight > 0 && double.IsFinite(lineHeight) ? lineHeight : m.LineHeight;
        var top = run.Baseline - requested * run.Baseline / m.LineHeight;
        var complete = line.FirstTextSourceIndex == 0 && line.Length >= text.Length;
        if (complete && _singleShape)
        {
            // SkParagraph's single shaping run uses CSS metrics for the paint rectangle.
            // Its natural line height is retained; extendHeight adds any excess below.
            return (top, requested + Math.Max(0, requested - m.LineHeight));
        }
        var rawTop = run.Baseline + m.Ascent;
        var rawBottom = run.Baseline + m.Descent;
        var ink = run.GlyphRun.InkBounds;
        // The Skia backend omits per-glyph positioning offsets in this conservative
        // box. Include their extremes before using it to prove that a clip is inert.
        var upperOffset = 0d;
        var lowerOffset = 0d;
        foreach (var glyph in run.ShapedBuffer)
        {
            upperOffset = Math.Min(upperOffset, glyph.GlyphOffset.Y);
            lowerOffset = Math.Max(lowerOffset, glyph.GlyphOffset.Y);
        }
        // An interior word space or multiple faces/directions forces the wrapper
        // path: both borders of this complete line then use typographic metrics.
        if (complete && wrapper)
        {
            // Avalonia's TextMetrics may use hhea while SkParagraph uses the
            // renderer's font metrics. A fallback glyph can extend above the hhea
            // ascent. Anchor the actual face's metrics to the original glyph origin.
            var native = SkiaTypefaceMetrics.For(run.ShapedBuffer.GlyphTypeface);
            if (native.Ascent > 0)
            {
                var size = run.ShapedBuffer.FontRenderingEmSize;
                rawTop = run.GlyphRun.BaselineOrigin.Y - native.Ascent * size;
                rawBottom = run.GlyphRun.BaselineOrigin.Y + native.Descent * size;
                if (ink.Bottom + lowerOffset <= rawBottom) return (rawTop, rawBottom - rawTop);
            }
        }

        // For wrapped or transformed paragraphs we cannot always recover the reference
        // edge metrics. Only use the common box when it contains the single glyphs.
        top = Math.Max(top, rawTop);
        var bottom = Math.Min(run.Baseline + requested * (m.LineHeight - run.Baseline) / m.LineHeight, rawBottom);
        if (ink.Top + upperOffset >= top && ink.Bottom + lowerOffset <= bottom) return (top, bottom - top);
        // A transformation may have inserted the mark itself. For this ambiguous
        // short line, measure the uniform-weight displayed string without its paint
        // spans, once, only when the choice of clip would affect real ink.
        if (complete && !wrapper && _measureFormattedShape is { } measure)
        {
            _measureFormattedShape = null;
            _singleShape = measure();
            if (_singleShape) return (run.Baseline - requested * run.Baseline / m.LineHeight,
                requested + Math.Max(0, requested - m.LineHeight));
        }
        return null;
    }

    // Use the same face tables, context, direction, language and features as Avalonia
    // 12.1.5 HarfBuzzTextShaper. Only take finer offsets when every glyph agrees.
    private int[]? CharacterOffsets(ShapedTextRun run, int start, int length)
    {
        var shaped = run.ShapedBuffer;
        var typeface = shaped.GlyphTypeface;
        using var face = new HB.Face(ReadTable) { UnitsPerEm = typeface.Metrics.DesignEmHeight };
        using var font = new HB.Font(face);
        font.SetFunctionsOpenType();
        using var language = new HB.Language(run.Properties.CultureInfo ?? CultureInfo.CurrentCulture);
        using var buffer = new HB.Buffer { ClusterLevel = HB.ClusterLevel.MonotoneCharacters };
        buffer.AddUtf16(text, start, length);
        buffer.GuessSegmentProperties();
        buffer.Direction = shaped.IsLeftToRight ? HB.Direction.LeftToRight : HB.Direction.RightToLeft;
        buffer.Language = language;
        var features = run.Properties.FontFeatures?.Select(f => new HB.Feature(HB.Tag.Parse(f.Tag),
            (uint)f.Value, (uint)f.Start, (uint)f.End)).ToArray();
        font.Shape(buffer, features ?? []);
        var glyphs = buffer.GetGlyphInfoSpan();
        if (glyphs.Length != shaped.Length) return null;
        var offsets = new int[glyphs.Length];
        for (var i = 0; i < glyphs.Length; i++)
        {
            if (glyphs[i].Codepoint != shaped[i].GlyphIndex) return null;
            var offset = (int)glyphs[i].Cluster;
            if (offset < start || offset >= start + length) return null;
            offsets[i] = offset;
        }
        return offsets;

        HB.Blob? ReadTable(HB.Face _, HB.Tag tag)
        {
            if (!typeface.PlatformTypeface.TryGetTable((uint)tag, out var table)) return null;
            if (!MemoryMarshal.TryGetArray(table, out var bytes)) bytes = table.ToArray();
            var handle = GCHandle.Alloc(bytes.Array, GCHandleType.Pinned);
            try
            {
                return new HB.Blob(handle.AddrOfPinnedObject() + bytes.Offset, bytes.Count, HB.MemoryMode.Duplicate);
            }
            finally { handle.Free(); }
        }
    }

    // Keep every glyph sharing a HarfBuzz cluster (including zero-advance marks).
    // Avalonia exposes these in visual order. Index them in source order for both directions.
    private static List<Cluster> GetClusters(ShapedTextRun run, int start, int length, int[]? offsets = null)
    {
        var buffer = run.ShapedBuffer;
        var firstCluster = run.GlyphRun.Metrics.FirstCluster;
        int Offset(int index) => offsets?[index] ?? start + buffer[index].GlyphCluster - firstCluster;
        List<Cluster> clusters = [];
        var x = 0d;
        for (var i = 0; i < buffer.Length;)
        {
            var glyph = i;
            var cluster = Offset(i);
            var left = x;
            do x += buffer[i++].GlyphAdvance;
            while (i < buffer.Length && Offset(i) == cluster);
            clusters.Add(new(cluster, 0, glyph, i, left, x));
        }
        if (!buffer.IsLeftToRight) clusters.Reverse();
        for (var i = 0; i < clusters.Count; i++)
            clusters[i] = clusters[i] with { End = i + 1 < clusters.Count ? clusters[i + 1].Start : start + length };
        return clusters;
    }

    private static Cluster At(List<Cluster> clusters, int sourceIndex)
    {
        var lo = 0;
        var hi = clusters.Count - 1;
        while (lo < hi)
        {
            var mid = lo + (hi - lo) / 2;
            if (clusters[mid].End <= sourceIndex) lo = mid + 1;
            else hi = mid;
        }
        return clusters[lo];
    }

    private double Edge(Cluster cluster, int offset, bool rtl)
    {
        if (offset == cluster.Start) return rtl ? cluster.Right : cluster.Left;
        if (offset == cluster.End) return rtl ? cluster.Left : cluster.Right;
        // SkParagraph Cluster::sizeToChar/sizeFromChar divides the advance by UTF-8 bytes.
        var before = Encoding.UTF8.GetByteCount(text.AsSpan(cluster.Start, offset - cluster.Start));
        var total = Encoding.UTF8.GetByteCount(text.AsSpan(cluster.Start, cluster.End - cluster.Start));
        var partial = (cluster.Right - cluster.Left) * before / total;
        return rtl ? cluster.Right - partial : cluster.Left + partial;
    }

    internal static void Draw(TextLine line, Dictionary<ShapedTextRun, List<Slice>> paints, DrawingContext context, Point origin)
    {
        var x = origin.X + line.Start;
        foreach (var item in line.TextRuns)
        {
            if (item is not DrawableTextRun run) continue;
            var position = new Point(x, origin.Y + line.Baseline - run.Baseline);
            if (run is ShapedTextRun shaped && paints.TryGetValue(shaped, out var slices))
            {
                foreach (var slice in slices)
                {
                    // Skia 12.1.5 invalidates its logical transform cache when a clip
                    // is popped. Restore the DIP matrix before the next glyph run,
                    // otherwise a scaled bitmap applies the DPI transform twice.
                    using var translation = context.PushTransform(Matrix.CreateTranslation(position));
                    var glyphOrigin = new Point(slice.X, 0);
                    if (slice.Clip is { } clip)
                    {
                        // Avalonia 12.1.5 records all Rect clips as antialiased RoundedRects.
                        // Adjacent translucent slices then bleed at the seam. The immediate
                        // and compositor paths below both reach the platform Rect overload.
                        if (context.GetType() == RetainedContext && slice.Drawing!.CreateContent() is { } content)
                            context.Custom(new HardGlyphClip(clip, content));
                        else
                            using (context.PushClip(clip)) slice.Run.Draw(context, glyphOrigin);
                    }
                    else slice.Run.Draw(context, glyphOrigin);
                }
            }
            else run.Draw(context, position);
            x += run.Size.Width;
        }
    }

    // RenderDataDrawingContext owns and disposes this immutable command after playback.
    private sealed class HardGlyphClip(Rect clip, ISceneBrushContent drawing) : ICustomDrawOperation
    {
        public Rect Bounds => clip.Intersect(drawing.Rect);
        public bool HitTest(Point point) => false;
        public bool Equals(ICustomDrawOperation? other) => ReferenceEquals(this, other);
        public void Render(ImmediateDrawingContext context)
        {
            using (context.PushClip(clip)) drawing.Render(context.PlatformImpl, null);
        }
        public void Dispose() => drawing.Dispose();
    }

    internal static void Release(Dictionary<ShapedTextRun, List<Slice>>? paints)
    {
        if (paints is null) return;
        foreach (var slices in paints.Values)
        foreach (var slice in slices) slice.Run.Dispose();
    }
}
