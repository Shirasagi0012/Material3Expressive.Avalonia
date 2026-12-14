// TextFieldBuffer.kt and TextStyleBuffer.kt at the fixed Foundation baseline. Apache-2.0.
using System.Collections.Immutable;
using Avalonia.Input.TextInput;

namespace Material3Expressive.Components;

public sealed partial class TextFieldBuffer
{
    private readonly ImmutableArray<TextFieldStyleRange> _originalStyles;
    private List<TrackedTextFieldStyle>? _styles;
    private bool _finished;

    internal ImmutableArray<TextFieldStyleRange> Styles => _styles?.Select(s => s.Value).ToImmutableArray() ?? [];
    internal IReadOnlyList<TextFieldStyleRange> OutputStyles =>
        _styles?.Where(s => s.Value.Style.IsEffective).Select(s => s.Value).ToArray() ?? [];

    internal void FinishOutput()
    {
        _outputOffsets = null;
        FinishStyles();
    }

    internal void FinishStyles()
    {
        _finished = true;
        if (_styles is null) return;
        foreach (var style in _styles) style.Invalidate();
    }

    private void RestoreStyles()
    {
        if (_styles is not null)
            foreach (var style in _styles) style.Invalidate();
        _styles = _finished || _originalStyles.IsDefaultOrEmpty
            ? null : _originalStyles.Select(s => new TrackedTextFieldStyle(this, s)).ToList();
    }

    /// <summary>Add a UTF-16 span that expands on insertions at the end.</summary>
    public void AddStyle(TextFieldSpanStyle style, int start, int end) =>
        AddStyle(style, new(start, end), TextFieldStyleExpansion.AtEnd);

    /// <summary>Later spans override only properties they specify. An empty range yields an invalid handle.</summary>
    public TrackedTextFieldStyle AddStyle(TextFieldSpanStyle style, TextSelection range, TextFieldStyleExpansion expansion)
    {
        if (_finished) throw new InvalidOperationException("This buffer does not accept styles.");
        ArgumentNullException.ThrowIfNull(style);
        if (!Enum.IsDefined(expansion)) throw new ArgumentOutOfRangeException(nameof(expansion));
        if ((uint)range.Start > Length || (uint)range.End > Length) throw new ArgumentOutOfRangeException(nameof(range));
        if (range.End < range.Start) throw new ArgumentException("Style end must not precede its start.", nameof(range));
        var handle = new TrackedTextFieldStyle(this, new(style, range.Start, range.End, expansion));
        if (range.Start == range.End) handle.Invalidate();
        else
        {
            Changes.Track(range.Start, range.End, range.End - range.Start);
            (_styles ??= []).Add(handle);
        }
        return handle;
    }

    /// <summary>Query intersecting spans in application order. A caret includes the start and excludes the end.</summary>
    public IReadOnlyList<TrackedTextFieldStyle> GetSpanStyles(TextSelection range) =>
        _styles?.Where(s => s.IsValid && s.Value.Intersects(range, Length)).ToArray() ?? [];

    /// <summary>Remove just this occurrence, regardless of other identical spans.</summary>
    public bool RemoveStyle(TrackedTextFieldStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);
        if (!style.IsValid || _styles?.Remove(style) != true) return false;
        style.Invalidate();
        return true;
    }

    private void ReplaceStyledRange(int start, int end, int inserted)
    {
        if (_styles is not { Count: > 0 }) return;
        // Delete first. A span that vanishes cannot grow back as part of the insertion.
        int AfterDeletion(int offset) => offset - Math.Clamp(offset - start, 0, end - start);
        for (var i = _styles.Count - 1; i >= 0; --i)
        {
            var handle = _styles[i];
            var span = handle.Value;
            var left = AfterDeletion(span.Start);
            var right = AfterDeletion(span.End);
            if (left == right)
            {
                handle.Invalidate();
                _styles.RemoveAt(i);
                continue;
            }
            var expandStart = span.Expansion is TextFieldStyleExpansion.AtStart or TextFieldStyleExpansion.AtBoth;
            var expandEnd = span.Expansion is TextFieldStyleExpansion.AtEnd or TextFieldStyleExpansion.AtBoth;
            if (left > start || left == start && !expandStart) left += inserted;
            if (right > start || right == start && expandEnd) right += inserted;
            handle.Value = span with { Start = left, End = right };
        }
    }
}
