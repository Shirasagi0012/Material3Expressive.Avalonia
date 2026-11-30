using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using Avalonia.Controls.Presenters;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Fonts;
using SkiaSharp;

namespace Material3Expressive.Components;

// After text layout BasicTextField uses the first line's bottom as its single-line viewport.
// Skiko uses the empty paragraph's alphabetic baseline and the font's unshaped descent.
internal sealed record SearchInputLineMetrics(double Ascent, double Descent, double Leading)
{
    private static readonly ConditionalWeakTable<GlyphTypeface, SearchInputLineMetrics> Cache = new();

    internal static double EmptyLineHeight(SearchBarInputField field, TextPresenter presenter)
    {
        var projected = field.OutputTransformation is not null && (field.PasswordChar == default || field.RevealPassword);
        var empty = projected && presenter is SecureTextPresenter editor ? editor.DisplayedText.Length == 0
            : string.IsNullOrEmpty(presenter.Text) && string.IsNullOrEmpty(presenter.PreeditText);
        if (!empty) return 0;
        var face = new Typeface(presenter.FontFamily, presenter.FontStyle, presenter.FontWeight, presenter.FontStretch);
        var metrics = Cache.GetValue(face.GlyphTypeface, Read);
        if (metrics.Ascent == 0) return 0;
        var scale = LayoutHelper.GetLayoutScale(presenter);
        var size = presenter.FontSize * scale;
        var lineHeight = presenter.LineHeight * scale;
        var intrinsic = Math.Floor((metrics.Ascent + metrics.Descent + metrics.Leading) * size + .5);
        var baseline = metrics.Ascent * size;
        if (lineHeight > size && double.IsFinite(lineHeight)) baseline += (lineHeight - intrinsic) / 2;
        var descent = metrics.Descent * size;
        if (double.IsFinite(lineHeight) && lineHeight > 0) descent += (lineHeight - size) / 2;
        return Math.Floor(baseline + descent) / scale;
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
