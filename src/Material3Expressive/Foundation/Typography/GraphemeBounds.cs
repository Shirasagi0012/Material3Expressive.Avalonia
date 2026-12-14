using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace Material3Expressive.Foundation.Typography;

// TextLine.GetTextBounds returns whole shaping clusters. SkParagraph selects complete
// graphemes, including portions of a ligature, and uses the run's metrics for STRUT boxes.
internal readonly record struct GraphemeBounds(int Start, int End, double Left, double Right,
    FlowDirection Direction, ShapedTextRun? Run)
{
    internal double Leading => Direction == FlowDirection.LeftToRight ? Left : Right;
    internal double Trailing => Direction == FlowDirection.LeftToRight ? Right : Left;

    // SkParagraph picks the near half using paragraph direction, even in the opposite run.
    internal int Hit(double x, FlowDirection paragraphDirection) =>
        (x < (Left + Right) / 2) == (paragraphDirection == FlowDirection.LeftToRight) ? Start : End;

    internal static List<GraphemeBounds> Read(TextLine line, string? text, int limit, bool ligaturesOnly = false)
    {
        var result = new List<GraphemeBounds>();
        // The formatter can supply a space solely to measure an empty paragraph.
        if (text is not null) limit = Math.Min(limit, text.Length);
        if (limit <= line.FirstTextSourceIndex) return result;
        var runs = line.GetTextBounds(line.FirstTextSourceIndex, line.Length)
            .SelectMany(fragment => fragment.TextRunBounds)
            .OrderBy(bound => bound.TextSourceCharacterIndex);
        foreach (var bound in runs)
        {
            var index = bound.TextSourceCharacterIndex;
            if (index >= limit) break;
            if (bound.TextRun is not ShapedTextRun { ShapedBuffer.Length: > 0 } run)
            {
                if (!ligaturesOnly && bound.TextRun is DrawableTextRun)
                    result.Add(new(index, index + 1, bound.Rectangle.Left, bound.Rectangle.Right, FlowDirection.LeftToRight, null));
                continue;
            }
            var rtl = !run.ShapedBuffer.IsLeftToRight;
            var direction = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            foreach (var cluster in GlyphCluster.From(run, index, run.Length))
            {
                if (cluster.Start >= limit) break;
                var origin = bound.Rectangle.Left;
                // A masked surrogate pair still occupies two source units. Its projected glyphs
                // alone define the boundaries. Never ask the secure editor for the underlying text.
                if (text is null || cluster.End > text.Length)
                {
                    if (!ligaturesOnly) result.Add(new(cluster.Start, cluster.End, origin + cluster.Left, origin + cluster.Right, direction, run));
                    continue;
                }
                if (ligaturesOnly && cluster.End == cluster.Start + 1) continue;
                for (var start = cluster.Start; start < Math.Min(cluster.End, limit);)
                {
                    var previous = result.Count == 0 ? default : result[^1];
                    var continued = start < previous.End;
                    var end = continued ? previous.End : start + StringInfo.GetNextTextElementLength(text.AsSpan(start));
                    if (ligaturesOnly && start == cluster.Start && end >= cluster.End) break;
                    var a = origin + cluster.Left;
                    var b = origin + cluster.Right;
                    // SkParagraph insets each edge independently in Float. Even the two sides of
                    // an internal ligature stop can differ by a unit in the last place.
                    if (start > cluster.Start || end < cluster.End)
                    {
                        var before = (float)cluster.WidthOf(text, cluster.Start, start);
                        var after = (float)cluster.WidthOf(text, Math.Min(end, cluster.End), cluster.End);
                        a = (float)a + (rtl ? after : before);
                        b = (float)b - (rtl ? before : after);
                    }
                    if (continued)
                        result[^1] = previous with { Left = Math.Min(previous.Left, Math.Min(a, b)),
                            Right = Math.Max(previous.Right, Math.Max(a, b)) };
                    else
                        result.Add(new(start, end, Math.Min(a, b), Math.Max(a, b), direction, run));
                    start = end;
                }
            }
        }
        return result;
    }

    internal static void AppendRanges(List<Rect> result, List<GraphemeBounds> glyphs,
        int start, int end, double x, double top, double height)
    {
        GraphemeBounds? previous = null;
        foreach (var glyph in glyphs)
        {
            if (glyph.Start >= end) break;
            if (glyph.Start < start || glyph.End > end) continue;
            var bounds = new Rect(glyph.Left + x, top, glyph.Right - glyph.Left, height);
            if (previous is { } last && last.End == glyph.Start && last.Direction == glyph.Direction &&
                ReferenceEquals(last.Run, glyph.Run))
                result[^1] = result[^1].Union(bounds);
            else
                result.Add(bounds);
            previous = glyph;
        }
    }
}
