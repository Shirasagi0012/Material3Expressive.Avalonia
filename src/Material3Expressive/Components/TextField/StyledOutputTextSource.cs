using Avalonia.Input.TextInput;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Media.TextFormatting.Unicode;
using Avalonia.Utilities;

namespace Material3Expressive.Components;

// FormattedTextSource rounds every style run up to a grapheme. Fixed Core shapes
// separately when the effective weight changes at a scalar boundary inside a grapheme.
internal sealed class StyledOutputTextSource(string text, string alternate, TextRunProperties defaults,
    IReadOnlyList<ValueSpan<TextRunProperties>> styles, int[] cuts) : ITextSource
{
    // The paragraph formatter requests runs by absolute UTF-16 offset.
    internal int Limit { get; set; } = text.Length;

    internal static (int[] Cuts, IReadOnlyList<TextSelection> Clusters)? FindCuts(string text,
        IReadOnlyList<ValueSpan<TextRunProperties>> styles, FontWeight defaultWeight)
    {
        List<int>? candidates = null;
        var previousEnd = 0;
        var previousWeight = defaultWeight;
        foreach (var span in styles)
        {
            if (previousEnd < span.Start)
            {
                if (previousWeight != defaultWeight) CheckBoundary(previousEnd);
                previousWeight = defaultWeight;
            }
            var weight = span.Value.Typeface.Weight;
            if (weight != previousWeight) CheckBoundary(span.Start);
            previousEnd = span.Start + span.Length;
            previousWeight = weight;
        }
        if (previousWeight != defaultWeight) CheckBoundary(previousEnd);
        if (candidates is null) return null;

        var graphemes = new GraphemeEnumerator(text);
        var cuts = new List<int>();
        var clusters = new List<TextSelection>();
        var next = 0;
        var start = 0;
        while (next < candidates.Count && graphemes.MoveNext(out var grapheme))
        {
            var end = start + grapheme.Length;
            var previousCount = cuts.Count;
            while (next < candidates.Count && candidates[next] < end)
            {
                var candidate = candidates[next++];
                if (candidate > start) cuts.Add(candidate);
            }
            if (previousCount < cuts.Count) clusters.Add(new(start, end));
            start = end;
        }
        return cuts.Count == 0 ? null : (cuts.ToArray(), clusters);

        void CheckBoundary(int index)
        {
            if (index <= 0 || index >= text.Length) return;
            var left = text[index - 1];
            var right = text[index];
            // No shaping boundary between CR and LF or between the halves of a Unicode scalar.
            if (char.IsAscii(left) && char.IsAscii(right) || char.IsSurrogatePair(left, right)) return;
            (candidates ??= []).Add(index);
        }
    }

    public TextRun? GetTextRun(int index)
    {
        if (index >= Limit) return null;
        if (styles.Count == 0 && cuts.Length == 0)
            return new TextCharacters(text.AsMemory(index, Limit - index), defaults);
        var properties = defaults;
        var end = Limit;
        foreach (var span in styles)
        {
            if (span.Start > index) { end = span.Start; break; }
            if (span.Start + span.Length <= index) continue;
            properties = span.Value;
            end = span.Start + span.Length;
            break;
        }

        var next = Array.BinarySearch(cuts, index + 1);
        if (next < 0) next = ~next;
        var nextCut = next < cuts.Length ? Math.Min(Limit, cuts[next]) : Limit;
        // Keep Avalonia's normal grapheme rounding everywhere else, including surrogate pairs.
        var graphemes = new GraphemeEnumerator(text.AsSpan(index));
        var limit = index;
        while (limit < end && limit < nextCut && graphemes.MoveNext(out var grapheme))
            limit += grapheme.Length;
        // TextFormatter reunites adjacent, contiguous buffers when fallback temporarily
        // resolves both weights to the same face. Break contiguity only at the chosen cuts;
        // each buffer preserves all original UTF-16 offsets for fallback and caret mapping.
        var backing = next % 2 == 0 ? text : alternate;
        return new TextCharacters(backing.AsMemory(index, Math.Min(limit, nextCut) - index), properties);
    }
}
