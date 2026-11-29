// Foundation ChangeTracker.kt at the fixed baseline. Apache-2.0.
using System.Collections;
using Avalonia.Input.TextInput;

namespace Material3Expressive.Components;

/// <summary>One contiguous edit, expressed in both the current buffer and its original text.</summary>
public readonly record struct TextFieldChange(TextSelection Range, TextSelection OriginalRange);

public sealed class TextFieldChanges : IReadOnlyList<TextFieldChange>
{
    private readonly List<TextFieldChange> _changes = [];
    public int Count => _changes.Count;
    public TextFieldChange this[int index] => _changes[index];
    public IEnumerator<TextFieldChange> GetEnumerator() => _changes.GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public void ForEachChange(Action<TextFieldChange> visit)
    {
        ArgumentNullException.ThrowIfNull(visit);
        for (var i = 0; i < Count; i++) visit(this[i]);
    }
    public void ForEachChangeReversed(Action<TextFieldChange> visit)
    {
        ArgumentNullException.ThrowIfNull(visit);
        for (var i = Count - 1; i >= 0; i--) visit(this[i]);
    }

    internal void Clear() => _changes.Clear();

    internal void Track(int start, int end, int insertedLength)
    {
        if (start == end && insertedLength == 0) return;
        var delta = insertedLength - (end - start);
        // Existing ranges are in the buffer immediately before this operation.
        // Touching either endpoint merges a change, including a collapsed deletion.
        var first = 0;
        while (first < Count && this[first].Range.End < start) first++;
        var after = first;
        while (after < Count && this[after].Range.Start <= end) after++;
        var previousDelta = first == 0 ? 0 : this[first - 1].Range.End - this[first - 1].OriginalRange.End;
        TextFieldChange merged;
        if (first == after)
        {
            merged = new(new(start, end + delta), new(start - previousDelta, end - previousDelta));
        }
        else
        {
            var left = this[first];
            var right = this[after - 1];
            var originalStart = start < left.Range.Start ? start : left.OriginalRange.Start;
            var originalEnd = end > right.Range.End ? end - (right.Range.End - right.OriginalRange.End) : right.OriginalRange.End;
            merged = new(new(Math.Min(start, left.Range.Start), Math.Max(end, right.Range.End) + delta), new(originalStart, originalEnd));
            _changes.RemoveRange(first, after - first);
        }
        _changes.Insert(first, merged);
        for (var i = first + 1; i < Count; i++)
        {
            var change = this[i];
            _changes[i] = change with { Range = new(change.Range.Start + delta, change.Range.End + delta) };
        }
    }
}
