using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using Avalonia.Media;
using Avalonia.Media.Fonts;
using SkiaSharp;

namespace Material3Expressive.Foundation.Typography;

// Skia metrics in em units from the supplied face. The caller chooses
// its baseline, line height and rounding after applying the rendering em size.
internal sealed record SkiaTypefaceMetrics(double Ascent, double Descent, double Leading)
{
    private static readonly ConditionalWeakTable<GlyphTypeface, SkiaTypefaceMetrics> Cache = new();

    internal static SkiaTypefaceMetrics For(GlyphTypeface face) => Cache.GetValue(face, Read);

    private static SkiaTypefaceMetrics Read(GlyphTypeface glyph)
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
