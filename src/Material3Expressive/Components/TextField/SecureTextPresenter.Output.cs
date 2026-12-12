using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.TextFormatting;
using Avalonia.Utilities;
using System.Runtime.InteropServices;

namespace Material3Expressive.Components;

internal sealed partial class SecureTextPresenter
{
    // Avalonia 12.1.5 TextCharacters first tries the preceding run's fallback face, even
    // across a weight change. Keep the shaper's script, cluster boundaries and family;
    // only repeat layout if that family can supply the requested weight.
    private static IReadOnlyList<ValueSpan<TextRunProperties>>? ResolveFallbackWeights(TextLayout layout,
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
            if (props.Typeface.Weight == expected.Weight) continue;
            var face = new Typeface(props.Typeface.FontFamily, expected.Style, expected.Weight, expected.Stretch);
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

    // TextLayout takes ordered, disjoint runs of complete properties. Compose span styles
    // can overlap and inherit individual properties from every earlier style still in range.
    private IReadOnlyList<ValueSpan<TextRunProperties>> CreateOutputRuns(int length, Typeface typeface,
        IReadOnlyList<TextFieldStyleRange> styles, ValueSpan<TextRunProperties>? editingOverlay)
    {
        const int overlayIndex = -1;
        var boundaries = new List<(int Offset, int Index, bool Starts)>();
        for (var i = 0; i < styles.Count; i++)
        {
            var range = styles[i];
            AddRange(i, range.Start, range.End);
        }
        if (editingOverlay is { } overlay) AddRange(overlayIndex, overlay.Start, overlay.Start + overlay.Length);
        boundaries.Sort((left, right) => left.Offset.CompareTo(right.Offset));

        var colors = new SortedSet<int>();
        var weights = new SortedSet<int>();
        var runs = new List<ValueSpan<TextRunProperties>>();
        var inOverlay = false;
        var previous = 0;
        foreach (var (offset, index, starts) in boundaries)
        {
            if (previous < offset && (inOverlay || colors.Count > 0 || weights.Count > 0))
            {
                var layer = inOverlay ? editingOverlay!.Value.Value : null;
                var face = weights.Count == 0 ? typeface
                    : new Typeface(FontFamily, FontStyle, styles[weights.Max].Style.FontWeight!.Value, FontStretch);
                // Selection may supply its own foreground; IME underlining composes with output color.
                var brush = layer is { TextDecorations: null } ? layer.ForegroundBrush
                    : colors.Count == 0 ? Foreground : new ImmutableSolidColorBrush(styles[colors.Max].Style.Foreground!.Value);
                runs.Add(new(previous, offset - previous, new GenericTextRunProperties(face, FontSize,
                    layer?.TextDecorations, brush, fontFeatures: FontFeatures)));
            }
            if (index == overlayIndex) inOverlay = starts;
            else
            {
                var style = styles[index].Style;
                if (style.Foreground.HasValue) SetActive(colors, index, starts);
                if (style.FontWeight.HasValue) SetActive(weights, index, starts);
            }
            previous = offset;
        }
        return runs;

        void AddRange(int index, int start, int end)
        {
            end = Math.Min(length, end); // A single-line layout can clip the formatted text.
            if (start >= end) return;
            boundaries.Add((start, index, true));
            boundaries.Add((end, index, false));
        }

        static void SetActive(SortedSet<int> active, int index, bool starts)
        {
            if (starts) active.Add(index);
            else active.Remove(index);
        }
    }
}
