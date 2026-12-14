using System.Text;
using Avalonia.Media.TextFormatting;

namespace Material3Expressive.Foundation.Typography;

// Source offsets are in paragraph UTF-16 units. Coordinates and glyph indices are run-local.
internal readonly record struct GlyphCluster(int Start, int End, int FirstGlyph, int LastGlyph, double Left, double Right)
{
    // Keep every glyph sharing a HarfBuzz cluster (including zero-advance marks).
    // Avalonia exposes these in visual order. Index them in source order for both directions.
    internal static List<GlyphCluster> From(ShapedTextRun run, int start, int length, int[]? offsets = null)
    {
        var buffer = run.ShapedBuffer;
        var firstCluster = run.GlyphRun.Metrics.FirstCluster;
        int Offset(int index) => offsets?[index] ?? start + buffer[index].GlyphCluster - firstCluster;
        List<GlyphCluster> clusters = [];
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

    internal static GlyphCluster At(List<GlyphCluster> clusters, int sourceIndex)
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

    internal double Edge(string text, int offset, bool rtl)
    {
        if (offset == Start) return rtl ? Right : Left;
        if (offset == End) return rtl ? Left : Right;
        var partial = WidthOf(text, Start, offset);
        return rtl ? Right - partial : Left + partial;
    }

    // SkParagraph Cluster::sizeToChar/sizeFromChar divides the advance by UTF-8 bytes.
    internal double WidthOf(string text, int from, int to)
    {
        var bytes = Encoding.UTF8.GetByteCount(text.AsSpan(from, to - from));
        var total = Encoding.UTF8.GetByteCount(text.AsSpan(Start, End - Start));
        return (Right - Left) * bytes / total;
    }
}
