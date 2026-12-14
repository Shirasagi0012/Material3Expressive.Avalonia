// TextFieldBuffer.kt and TextStyleBuffer.kt at the fixed Foundation baseline. Apache-2.0.
using System.Collections.Immutable;
using Avalonia.Input.TextInput;

namespace Material3Expressive.Components;

internal readonly record struct TextFieldStyles(ImmutableArray<TextFieldStyleRange> Spans,
    ImmutableArray<TextFieldParagraphRange> Paragraphs)
{
    internal bool IsEmpty => Spans.IsDefaultOrEmpty && Paragraphs.IsDefaultOrEmpty;

    internal static bool Intersects(TextSelection query, int length, int start, int end)
    {
        var left = Math.Clamp(Math.Min(query.Start, query.End), 0, length);
        var right = Math.Clamp(Math.Max(query.Start, query.End), 0, length);
        return left < end && (left == right ? start <= left : start < right);
    }
}

public sealed partial class TextFieldBuffer
{
    private readonly TextFieldStyles _originalStyles;
    private List<TrackedTextFieldRange>? _styles;
    private bool _finished;

    internal TextFieldStyles Styles => new(
        _styles?.OfType<TrackedTextFieldStyle>().Select(s => s.Value).ToImmutableArray() ?? [],
        ParagraphStyles);
    internal ImmutableArray<TextFieldParagraphRange> ParagraphStyles =>
        _styles?.OfType<TrackedTextFieldParagraph>().Select(s => s.Value).ToImmutableArray() ?? [];

    internal IReadOnlyList<TextFieldStyleRange> OutputStyles =>
        _styles?.OfType<TrackedTextFieldStyle>().Select(s => s.Value).Where(s => s.Style.IsEffective).ToArray() ?? [];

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
        _styles = null;
        if (_finished || _originalStyles.IsEmpty) return;
        _styles = [.. _originalStyles.Spans.Select(s => new TrackedTextFieldStyle(this, s)),
                   .. _originalStyles.Paragraphs.Select(s => new TrackedTextFieldParagraph(this, s))];
    }

    /// <summary>Add a UTF-16 span that expands on insertions at the end.</summary>
    public void AddStyle(TextFieldSpanStyle style, int start, int end) =>
        AddStyle(style, new(start, end), TextFieldStyleExpansion.AtEnd);

    /// <summary>Later spans override only properties they specify. An empty range yields an invalid handle.</summary>
    public TrackedTextFieldStyle AddStyle(TextFieldSpanStyle style, TextSelection range, TextFieldStyleExpansion expansion)
    {
        ValidateStyle(style, range, expansion);
        return Track(new TrackedTextFieldStyle(this, new(style, range.Start, range.End, expansion)));
    }

    /// <summary>Start a new paragraph at each edge of the range, expanding on insertion at the end.</summary>
    public void AddParagraphStyle(TextFieldParagraphStyle style, int start, int end) =>
        AddParagraphStyle(style, new(start, end), TextFieldStyleExpansion.AtEnd);

    public TrackedTextFieldParagraph AddParagraphStyle(TextFieldParagraphStyle style, TextSelection range,
        TextFieldStyleExpansion expansion)
    {
        ValidateStyle(style, range, expansion);
        return Track(new TrackedTextFieldParagraph(this, new(style, range.Start, range.End, expansion)));
    }

    private void ValidateStyle(object style, TextSelection range, TextFieldStyleExpansion expansion)
    {
        if (_finished) throw new InvalidOperationException("This buffer does not accept styles.");
        ArgumentNullException.ThrowIfNull(style);
        if (!Enum.IsDefined(expansion)) throw new ArgumentOutOfRangeException(nameof(expansion));
        if ((uint)range.Start > Length || (uint)range.End > Length) throw new ArgumentOutOfRangeException(nameof(range));
        if (range.End < range.Start) throw new ArgumentException("Style end must not precede its start.", nameof(range));
    }

    private T Track<T>(T handle) where T : TrackedTextFieldRange
    {
        var range = handle.Range;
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
        Intersecting<TrackedTextFieldStyle>(range);

    public IReadOnlyList<TrackedTextFieldParagraph> GetParagraphStyles(TextSelection range) =>
        Intersecting<TrackedTextFieldParagraph>(range);

    private IReadOnlyList<T> Intersecting<T>(TextSelection range) where T : TrackedTextFieldRange =>
        _styles?.OfType<T>().Where(s => s.IsValid && TextFieldStyles.Intersects(range, Length, s.Start, s.End)).ToArray() ?? [];

    /// <summary>Remove just this occurrence, regardless of other identical spans.</summary>
    public bool RemoveStyle(TrackedTextFieldStyle style) => RemoveStyle((TrackedTextFieldRange)style);

    public bool RemoveStyle(TrackedTextFieldRange style)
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
            var left = AfterDeletion(handle.Start);
            var right = AfterDeletion(handle.End);
            if (left == right)
            {
                handle.Invalidate();
                _styles.RemoveAt(i);
                continue;
            }
            var expandStart = handle.Policy is TextFieldStyleExpansion.AtStart or TextFieldStyleExpansion.AtBoth;
            var expandEnd = handle.Policy is TextFieldStyleExpansion.AtEnd or TextFieldStyleExpansion.AtBoth;
            if (left > start || left == start && !expandStart) left += inserted;
            if (right > start || right == start && expandEnd) right += inserted;
            (handle.Start, handle.End) = (left, right);
        }
    }
}
