using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.TextFormatting;
using Avalonia.Utilities;

namespace Material3Expressive.Components;

internal sealed partial class SecureTextPresenter
{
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
