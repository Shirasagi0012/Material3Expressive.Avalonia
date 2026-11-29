// TextUndoManager.kt, UndoState.kt and internal/undo/TextUndoOperation.kt. Apache-2.0.
using System.ComponentModel;
using Avalonia.Input.TextInput;

namespace Material3Expressive.Components;

internal sealed record TextUndoOperation(int Index, string Before, string After, TextSelection BeforeSelection,
    TextSelection AfterSelection, long TimeMillis, bool CanMerge)
{
    private int DeleteDirection => After.Length == 0 && AfterSelection.Start == AfterSelection.End && BeforeSelection.Start == BeforeSelection.End
        ? BeforeSelection.Start > AfterSelection.Start ? -1 : 1 : 0;

    internal TextUndoOperation? Merge(TextUndoOperation next)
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
    private TextUndoOperation? _staging;
    private readonly List<TextUndoOperation> _undo = [];
    private readonly Stack<TextUndoOperation> _redo = new();
    internal TextFieldUndoState(TextFieldState owner, TimeProvider clock) => (_owner, _clock) = (owner, clock);
    public bool CanUndo => _staging is not null || _undo.Count != 0;
    public bool CanRedo => _staging is null && _redo.Count != 0;
    public event PropertyChangedEventHandler? PropertyChanged;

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
        var operation = new TextUndoOperation(index, before, after, buffer.OriginalSelection, buffer.Selection,
            _clock.GetUtcNow().ToUnixTimeMilliseconds(), single && allowMerge);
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
        var text = _owner.Text.Remove(index, removed).Insert(index, inserted);
        _owner.Publish(text, new(Math.Clamp(selection.Start, 0, text.Length), Math.Clamp(selection.End, 0, text.Length)));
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
