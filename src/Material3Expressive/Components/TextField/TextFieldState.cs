// TextFieldState.kt and TextFieldBuffer.kt at the fixed Foundation baseline. Apache-2.0.
using System.ComponentModel;
using System.Collections.Immutable;
using System.Text;
using Avalonia.Input.TextInput;
using Avalonia.Utilities;

namespace Material3Expressive.Components;

/// <summary>Persisted edit history in bottom-to-top order, with the pending merge stored separately.</summary>
public sealed record TextFieldStateSnapshot(string Text, TextSelection Selection, TextFieldHistoryEntry? Staging,
    ImmutableArray<TextFieldHistoryEntry> Undo, ImmutableArray<TextFieldHistoryEntry> Redo)
{
    /// <summary>Saved character styles. Snapshots predating styled drafts have no spans.</summary>
    public ImmutableArray<TextFieldStyleRange> TextStyles { get; init; } = [];
    public ImmutableArray<TextFieldParagraphRange> ParagraphStyles { get; init; } = [];
}

/// <summary>Committed text and UTF-16 selection for a state-based Material text field.</summary>
public sealed class TextFieldState : INotifyPropertyChanged
{
    private int _editing;
    public string Text { get; private set; }
    public TextSelection Selection { get; private set; }
    public TextFieldUndoState UndoState { get; }
    internal TextFieldStyles Styles { get; private set; } = new([], []);
    public ImmutableArray<TextFieldStyleRange> TextStyles => Styles.Spans;
    public ImmutableArray<TextFieldParagraphRange> ParagraphStyles => Styles.Paragraphs;

    /// <summary>Read the intersecting UTF-16 spans in application order without starting an edit.</summary>
    public IReadOnlyList<TextFieldStyleRange> GetSpanStyles(TextSelection range) =>
        TextStyles.Where(s => TextFieldStyles.Intersects(range, Text.Length, s.Start, s.End)).ToArray();

    public IReadOnlyList<TextFieldParagraphRange> GetParagraphStyles(TextSelection range) =>
        ParagraphStyles.Where(s => TextFieldStyles.Intersects(range, Text.Length, s.Start, s.End)).ToArray();

    public event PropertyChangedEventHandler? PropertyChanged;

    public TextFieldState() : this(string.Empty) { }
    public TextFieldState(string initialText, TextSelection? initialSelection = null) : this(initialText, initialSelection, TimeProvider.System) { }
    internal TextFieldState(string initialText, TextSelection? initialSelection, TimeProvider clock)
    {
        UndoState = new(this, clock);
        ArgumentNullException.ThrowIfNull(initialText);
        Text = initialText;
        var range = initialSelection ?? new TextSelection(initialText.Length, initialText.Length);
        Selection = new(Math.Clamp(range.Start, 0, Text.Length), Math.Clamp(range.End, 0, Text.Length));
    }

    public TextFieldStateSnapshot Save() => UndoState.Save();

    public static TextFieldState Restore(TextFieldStateSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var state = new TextFieldState(snapshot.Text, snapshot.Selection);
        bool Invalid(int start, int end, TextFieldStyleExpansion expansion) =>
            start < 0 || start >= end || end > state.Text.Length || !Enum.IsDefined(expansion);
        if (snapshot.TextStyles.IsDefault || snapshot.ParagraphStyles.IsDefault ||
            snapshot.TextStyles.Any(s => s.Style is null || Invalid(s.Start, s.End, s.Expansion)) ||
            snapshot.ParagraphStyles.Any(s => s.Style is null || Invalid(s.Start, s.End, s.Expansion)))
            throw new ArgumentException("Invalid saved style range.", nameof(snapshot));
        state.Styles = new(snapshot.TextStyles, snapshot.ParagraphStyles);
        state.UndoState.Restore(snapshot);
        return state;
    }

    /// <summary>Apply a synchronous UI-thread edit. Throwing from the callback discards its changes.</summary>
    public void Edit(Action<TextFieldBuffer> edit)
    {
        ArgumentNullException.ThrowIfNull(edit);
        if (Interlocked.Exchange(ref _editing, 1) != 0)
            throw new InvalidOperationException("A text field edit cannot be nested or run concurrently.");
        try
        {
            var buffer = new TextFieldBuffer(this);
            try { edit(buffer); }
            finally { buffer.FinishStyles(); }
            Commit(buffer, allowMerge: false);
        }
        finally { Volatile.Write(ref _editing, 0); }
    }

    internal void Subscribe(IWeakEventSubscriber<PropertyChangedEventArgs> subscriber)
    {
        WeakEvents.ThreadSafePropertyChanged.Subscribe(this, subscriber);
        WeakEvents.ThreadSafePropertyChanged.Subscribe(UndoState, subscriber);
    }

    internal void Unsubscribe(IWeakEventSubscriber<PropertyChangedEventArgs> subscriber)
    {
        WeakEvents.ThreadSafePropertyChanged.Unsubscribe(this, subscriber);
        WeakEvents.ThreadSafePropertyChanged.Unsubscribe(UndoState, subscriber);
    }

    internal void CommitNativeValue(string text, TextSelection selection, bool allowMerge, bool recordHistory = true)
    {
        if (Text == text) Publish(text, selection, Styles);
        else Commit(NativeEditBuffer(text, selection), allowMerge, recordHistory);
    }

    internal TextFieldBuffer NativeEditBuffer(string text, TextSelection range)
    {
        var buffer = new TextFieldBuffer(this);
        var removed = Text.Length - text.Length;
        // A native deletion leaves its cursor at the deletion start. With repeated
        // characters, a prefix/suffix diff alone would report the wrong occurrence.
        if (removed > 0 && range.Start == range.End &&
            Text.AsSpan(0, range.End).SequenceEqual(text.AsSpan(0, range.End)) &&
            Text.AsSpan(range.End + removed).SequenceEqual(text.AsSpan(range.End)))
            buffer.Delete(range.End, range.End + removed);
        else
        {
            var left = Math.Min(buffer.OriginalSelection.Start, buffer.OriginalSelection.End);
            var right = Math.Max(buffer.OriginalSelection.Start, buffer.OriginalSelection.End);
            if (text != buffer.OriginalText && range.Start == range.End && range.End >= left &&
                text.Length - range.End == buffer.OriginalText.Length - right &&
                text.AsSpan(0, left).SequenceEqual(buffer.OriginalText.AsSpan(0, left)) &&
                text.AsSpan(range.End).SequenceEqual(buffer.OriginalText.AsSpan(right)))
                buffer.Replace(left, right, text[left..range.End]);
            else buffer.SetTextIfChanged(text);
        }
        buffer.Selection = range;
        return buffer;
    }

    internal void Commit(TextFieldBuffer buffer, bool allowMerge, bool recordHistory = true)
    {
        var text = buffer.ToString();
        var availability = (UndoState.CanUndo, UndoState.CanRedo);
        if (recordHistory) UndoState.Record(buffer, text, allowMerge);
        Publish(text, buffer.Selection, buffer.Styles);
        if (recordHistory) UndoState.Notify(availability);
    }

    private void Publish(string text, TextSelection selection, TextFieldStyles styles)
    {
        var textChanged = text != Text;
        var selectionChanged = selection != Selection;
        var spansChanged = !TextStyles.AsSpan().SequenceEqual(styles.Spans.AsSpan());
        var paragraphsChanged = !ParagraphStyles.AsSpan().SequenceEqual(styles.Paragraphs.AsSpan());
        Text = text;
        Selection = selection;
        if (spansChanged || paragraphsChanged) Styles = styles;
        if (textChanged) PropertyChanged?.Invoke(this, new(nameof(Text)));
        if (selectionChanged) PropertyChanged?.Invoke(this, new(nameof(Selection)));
        if (spansChanged) PropertyChanged?.Invoke(this, new(nameof(TextStyles)));
        if (paragraphsChanged) PropertyChanged?.Invoke(this, new(nameof(ParagraphStyles)));
    }

    public void SetTextAndPlaceCursorAtEnd(string text) => Edit(buffer =>
    {
        buffer.Replace(0, buffer.Length, text);
        buffer.PlaceCursorAtEnd();
    });
    public void SetTextAndSelectAll(string text) => Edit(buffer =>
    {
        buffer.Replace(0, buffer.Length, text);
        buffer.SelectAll();
    });
    public void ClearText() => SetTextAndPlaceCursorAtEnd(string.Empty);
}

public sealed partial class TextFieldBuffer
{
    private readonly StringBuilder _text;
    private OutputOffsetMapping? _outputOffsets;
    private TextSelection _selection;
    public TextFieldChanges Changes { get; } = new();
    public string OriginalText { get; }
    public TextSelection OriginalSelection { get; }
    public int Length => _text.Length;
    public char this[int index] => _text[index];
    public bool HasSelection => _selection.Start != _selection.End;
    public TextSelection Selection
    {
        get => _selection;
        set
        {
            if ((uint)value.Start > Length || (uint)value.End > Length) throw new ArgumentOutOfRangeException(nameof(value));
            _selection = value;
        }
    }

    internal TextFieldBuffer(TextFieldState state) : this(state.Text, state.Selection, styles: state.Styles) { }

    internal TextFieldBuffer(string text, TextSelection selection, OutputOffsetMapping? outputOffsets = null,
        TextFieldStyles styles = default)
    {
        _outputOffsets = outputOffsets;
        _text = new(text);
        OriginalText = text;
        OriginalSelection = _selection = selection;
        _originalStyles = styles;
        RestoreStyles();
    }

    public void Replace(int start, int end, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (start > end) throw new ArgumentException("Replacement start must precede its end.", nameof(start));
        start = Math.Clamp(start, 0, Length);
        end = Math.Clamp(end, 0, Length);
        Changes.Track(start, end, text.Length);
        _outputOffsets?.Record(start, end - start, text.Length);
        ReplaceStyledRange(start, end, text.Length);
        var left = Math.Min(_selection.Start, _selection.End);
        var right = Math.Max(_selection.Start, _selection.End);
        if (right >= start)
        {
            // adjustTextRange preserves a reversed range only when it is strictly before the edit.
            var delta = text.Length - (end - start);
            if (left <= start && end <= right)
            {
                if (left == right) left += delta;
                right += delta;
            }
            else if (left > start && right < end) left = right = start + text.Length;
            else if (left >= end) { left += delta; right += delta; }
            else if (start < left) { left = start + text.Length; right += delta; }
            else right = start;
            _selection = new(left, right);
        }
        _text.Remove(start, end - start).Insert(start, text);
    }

    internal void SetTextIfChanged(string text)
    {
        var start = 0;
        var oldEnd = Length;
        var newEnd = text.Length;
        while (start < oldEnd && start < newEnd && _text[start] == text[start]) start++;
        while (oldEnd > start && newEnd > start && _text[oldEnd - 1] == text[newEnd - 1]) { oldEnd--; newEnd--; }
        if (start < oldEnd || start < newEnd) Replace(start, oldEnd, text[start..newEnd]);
    }

    public void Insert(int index, string text) => Replace(index, index, text);
    public void Delete(int start, int end) => Replace(start, end, string.Empty);
    public void Append(string text) => Insert(Length, text);
    public void PlaceCursorAtEnd() => Selection = new(Length, Length);
    public void SelectAll() => Selection = new(0, Length);
    public void RevertAllChanges()
    {
        _outputOffsets?.Clear();
        RestoreStyles();
        _text.Clear().Append(OriginalText);
        _selection = OriginalSelection;
        Changes.Clear();
    }
    public override string ToString() => _text.ToString();
}
