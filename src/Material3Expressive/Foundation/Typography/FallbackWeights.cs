using System.Runtime.InteropServices;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Utilities;
using SkiaSharp;

namespace Material3Expressive.Foundation.Typography;

internal static class FallbackWeights
{
    // Avalonia 12.1.5 TextCharacters first tries the preceding run's fallback face, even
    // across a weight change. Keep the shaper's script, cluster boundaries and family;
    // only repeat layout when a more appropriate face is available.
    internal static IReadOnlyList<ValueSpan<TextRunProperties>>? Resolve(TextLayout layout,
        string text, string? alternate, Typeface typeface, IReadOnlyList<ValueSpan<TextRunProperties>> overrides)
    {
        List<ValueSpan<TextRunProperties>>? fallbacks = null;
        foreach (var line in layout.TextLines)
        foreach (var run in line.TextRuns)
        {
            if (run.Properties is not { } properties || properties.Typeface.FontFamily.Equals(typeface.FontFamily) ||
                !MemoryMarshal.TryGetString(run.Text, out var source, out var start, out var length) ||
                !(ReferenceEquals(source, text) || ReferenceEquals(source, alternate)) || length == 0) continue;
            (fallbacks ??= []).Add(new(start, length, properties));
        }
        if (fallbacks is null) return null;
        // Bidi lines expose their runs in visual order. Match the source spans in logical order.
        fallbacks.Sort((left, right) => left.Start.CompareTo(right.Start));
        var needsCorrection = false;
        var index = 0;
        for (var i = 0; i < fallbacks.Count; i++)
        {
            var fallback = fallbacks[i];
            while (index < overrides.Count && overrides[index].Start + overrides[index].Length <= fallback.Start) index++;
            var expected = index < overrides.Count && overrides[index].Start <= fallback.Start
                ? overrides[index].Value.Typeface : typeface;
            var props = fallback.Value;
            var family = props.Typeface.FontFamily;
            var weight = expected.Weight;
            if (props.Typeface.GlyphTypeface.Weight != weight &&
                (family.Key is null || family.Key.Source == FontManager.Current.SystemFonts.Key ||
                 family.Key.Source is { IsAbsoluteUri: true, Scheme: FontManager.SystemFontScheme }))
            {
                // FontCollectionBase.PreferExactKey discards the system match when
                // its weight differs from the request. Skia can still prefer this
                // face to the previously cached one (for example 600 for 500).
                using var style = new SKFontStyle((int)weight, (int)expected.Stretch, expected.Style switch
                {
                    FontStyle.Italic => SKFontStyleSlant.Italic,
                    FontStyle.Oblique => SKFontStyleSlant.Oblique,
                    _ => SKFontStyleSlant.Upright
                });
                using var matched = SKFontManager.Default.MatchFamily(family.Name, style);
                if (matched is not null && matched.FamilyName.Equals(family.Name, StringComparison.OrdinalIgnoreCase))
                    weight = (FontWeight)matched.FontWeight;
            }
            if (props.Typeface.GlyphTypeface.Weight == weight) continue;
            var face = new Typeface(family, expected.Style, weight, expected.Stretch);
            if (!FontManager.Current.TryGetGlyphTypeface(face, out var glyphs) ||
                ReferenceEquals(glyphs, props.Typeface.GlyphTypeface)) continue;
            fallbacks[i] = new(fallback.Start, fallback.Length, new GenericTextRunProperties(face,
                props.FontRenderingEmSize, props.TextDecorations, props.ForegroundBrush, props.BackgroundBrush,
                props.BaselineAlignment, props.CultureInfo, props.FontFeatures));
            needsCorrection = true;
        }
        if (!needsCorrection) return null;

        // Pin adjacent fallback runs too: an unstyled letter following bold would otherwise
        // inherit the just-corrected bold face for the same reason. Preserve original overrides
        // outside these runs, including text which the initial line wrapping did not display.
        var corrected = new List<ValueSpan<TextRunProperties>>();
        index = 0;
        var position = 0;
        foreach (var fallback in fallbacks)
        {
            CopyOriginalBefore(fallback.Start);
            corrected.Add(fallback);
            position = fallback.Start + fallback.Length;
        }
        CopyOriginalBefore(text.Length);
        return corrected;

        void CopyOriginalBefore(int limit)
        {
            while (index < overrides.Count && overrides[index].Start < limit)
            {
                var original = overrides[index];
                var start = Math.Max(position, original.Start);
                var end = original.Start + original.Length;
                if (start < Math.Min(end, limit))
                    corrected.Add(new(start, Math.Min(end, limit) - start, original.Value));
                if (end > limit) break;
                index++;
            }
        }
    }
}
