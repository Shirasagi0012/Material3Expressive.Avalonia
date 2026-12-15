// TextUndoManager.kt, UndoState.kt and internal/undo/TextFieldHistoryEntry.kt. Apache-2.0.
using System.ComponentModel;
using System.Collections.Immutable;
using Avalonia.Input.TextInput;

namespace Material3Expressive.Components;

public sealed record TextFieldHistoryEntry(int Index, string Before, string After, TextSelection BeforeSelection,
    TextSelection AfterSelection, long TimeMillis)
{
    // The fixed Saver persists the timestamp but omits mergeability. A restored edit starts mergeable.
    internal bool CanMerge { get; init; } = true;
    private int DeleteDirection => After.Length == 0 && AfterSelection.Start == AfterSelection.End && BeforeSelection.Start == BeforeSelection.End
        ? BeforeSelection.Start > AfterSelection.Start ? -1 : 1 : 0;

    internal TextFieldHistoryEntry? Merge(TextFieldHistoryEntry next)
    {
        if (!CanMerge || !next.CanMerge || next.TimeMillis < TimeMillis || next.TimeMillis - TimeMillis >= 5000 ||
            After is "\n" or "\r\n" || next.After is "\n" or "\r\n") return null;
        if (Before.Length == 0 && next.Before.Length == 0 && Index + After.Length == next.Index)
            return this with { After = After + next.After, AfterSelection = next.AfterSelection };
        if (DeleteDirection == 0 || DeleteDirection != next.DeleteDirection) return null;
        if (Index == next.Index + next.Before.Length)
            return this with { Index = next.Index, Before = next.Before + Before, AfterSelection = next.AfterSelection };
        if (Index == next.Index)
            return this with { Before = Before + next.Before, AfterSelection = next.AfterSelection };
        return null;
    }
}

/// <summary>Shared edit history. Operations restore the text and the selection before or after the edit.</summary>
public sealed class TextFieldUndoState : INotifyPropertyChanged
{
    private readonly TextFieldState _owner;
    private readonly TimeProvider _clock;
    private TextFieldHistoryEntry? _staging;
    private readonly List<TextFieldHistoryEntry> _undo = [];
    private readonly Stack<TextFieldHistoryEntry> _redo = new();
    internal TextFieldUndoState(TextFieldState owner, TimeProvider clock) => (_owner, _clock) = (owner, clock);
    public bool CanUndo => _staging is not null || _undo.Count != 0;
    public bool CanRedo => _staging is null && _redo.Count != 0;
    public event PropertyChangedEventHandler? PropertyChanged;

    internal TextFieldStateSnapshot Save()
    {
        static TextFieldHistoryEntry Saved(TextFieldHistoryEntry edit) => edit with { CanMerge = true };
        return new(_owner.Text, _owner.Selection, _staging is null ? null : Saved(_staging),
            _undo.Select(Saved).ToImmutableArray(), _redo.Reverse().Select(Saved).ToImmutableArray())
            { TextStyles = _owner.TextStyles, ParagraphStyles = _owner.ParagraphStyles };
    }

    internal void Restore(TextFieldStateSnapshot snapshot)
    {
        if (snapshot.Undo.IsDefault || snapshot.Redo.IsDefault || (long)snapshot.Undo.Length + snapshot.Redo.Length > 100)
            throw new ArgumentException("Invalid undo/redo stack size.", nameof(snapshot));

        // Both stacks refer to the state before the staged edit. A staged branch can
        // coexist with an older redo stack until the next flush discards that branch.
        var baseText = snapshot.Staging is { } staging ? Replay(snapshot.Text, staging, true) : snapshot.Text;
        var undoText = baseText;
        foreach (var edit in snapshot.Undo.Reverse()) undoText = Replay(undoText, edit, true);
        var redoText = baseText;
        foreach (var edit in snapshot.Redo.Reverse()) redoText = Replay(redoText, edit, false);

        _staging = snapshot.Staging;
        _undo.AddRange(snapshot.Undo);
        foreach (var edit in snapshot.Redo) _redo.Push(edit);

        static string Replay(string text, TextFieldHistoryEntry? edit, bool backwards)
        {
            if (edit is null || edit.Before is null || edit.After is null || (edit.Before.Length == 0 && edit.After.Length == 0))
                throw new ArgumentException("Invalid saved edit.", nameof(snapshot));
            var removed = backwards ? edit.After : edit.Before;
            var inserted = backwards ? edit.Before : edit.After;
            if (edit.Index < 0 || edit.Index > text.Length - removed.Length ||
                !text.AsSpan(edit.Index, removed.Length).SequenceEqual(removed))
                throw new ArgumentException("Saved edits do not match the text.", nameof(snapshot));
            return text.Remove(edit.Index, removed.Length).Insert(edit.Index, inserted);
        }
    }

    internal void Record(TextFieldBuffer buffer, string text, bool allowMerge)
    {
        if (buffer.Changes.Count == 0) return;
        var original = buffer.OriginalText;
        var index = 0;
        var before = original;
        var after = text;
        var single = false;
        if (buffer.Changes.Count == 1)
        {
            var (current, previous) = buffer.Changes[0];
            single = previous.Start == current.Start && previous.Start >= 0 && previous.End >= previous.Start && previous.End <= original.Length &&
                current.Start >= 0 && current.End <= text.Length;
            if (single)
            {
                index = previous.Start;
                before = original[previous.Start..previous.End];
                after = text[current.Start..current.End];
            }
        }
        if (before.Length == 0 && after.Length == 0) return;
        var operation = new TextFieldHistoryEntry(index, before, after, buffer.OriginalSelection, buffer.Selection,
            _clock.GetUtcNow().ToUnixTimeMilliseconds()) { CanMerge = single && allowMerge };
        if (_staging?.Merge(operation) is { } merged) _staging = merged;
        else { Flush(); _staging = operation; }
    }

    public void Undo()
    {
        if (!CanUndo) return;
        var availability = (CanUndo, CanRedo);
        Flush();
        var op = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        _redo.Push(op);
        Apply(op.Index, op.After.Length, op.Before, op.BeforeSelection);
        Notify(availability);
    }

    public void Redo()
    {
        if (!CanRedo) return;
        var availability = (CanUndo, CanRedo);
        var op = _redo.Pop();
        _undo.Add(op);
        Apply(op.Index, op.Before.Length, op.After, op.AfterSelection);
        Notify(availability);
    }

    public void ClearHistory()
    {
        var availability = (CanUndo, CanRedo);
        _staging = null;
        _undo.Clear();
        _redo.Clear();
        Notify(availability);
    }

    private void Apply(int index, int removed, string inserted, TextSelection selection)
    {
        // TextUndoOperation replays a replacement. Surviving spans follow its boundaries.
        var buffer = new TextFieldBuffer(_owner);
        buffer.Replace(index, index + removed, inserted);
        buffer.Selection = new(Math.Clamp(selection.Start, 0, buffer.Length), Math.Clamp(selection.End, 0, buffer.Length));
        _owner.Commit(buffer, allowMerge: false, recordHistory: false);
    }

    private void Flush()
    {
        if (_staging is not { } op) return;
        _redo.Clear();
        if (_undo.Count == 100) _undo.RemoveAt(0);
        _undo.Add(op);
        _staging = null;
    }

    internal void Notify((bool Undo, bool Redo) previous)
    {
        if (previous.Undo != CanUndo) PropertyChanged?.Invoke(this, new(nameof(CanUndo)));
        if (previous.Redo != CanRedo) PropertyChanged?.Invoke(this, new(nameof(CanRedo)));
    }
}
