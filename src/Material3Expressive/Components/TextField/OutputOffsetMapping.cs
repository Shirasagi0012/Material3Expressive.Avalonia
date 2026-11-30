// OffsetMappingCalculator.kt, AndroidX Foundation. Apache-2.0.
using Avalonia.Input.TextInput;

namespace Material3Expressive.Components;

internal sealed class OutputOffsetMapping
{
    private readonly List<(int Offset, int Removed, int Added)> _operations = [];

    internal void Record(int offset, int removed, int added)
    {
        if (removed != added || removed > 1) _operations.Add((offset, removed, added));
    }

    internal void Clear() => _operations.Clear();

    internal TextSelection FromSource(int offset) => Map(offset, true);
    internal TextSelection FromDisplay(int offset) => Map(offset, false);

    private TextSelection Map(int offset, bool forward)
    {
        var range = new TextSelection(offset, offset);
        for (var i = 0; i < _operations.Count; i++)
        {
            var (at, removed, added) = _operations[forward ? i : _operations.Count - 1 - i];
            if (!forward) (removed, added) = (added, removed);
            range = new(Step(range.Start).Start, Step(range.End).End);

            TextSelection Step(int position)
            {
                if (position < at) return new(position, position);
                if (position == at) return new(at, removed == 0 ? at + added : at);
                if (position < at + removed) return new(at, at + added);
                var shifted = position - removed + added;
                return new(shifted, shifted);
            }
        }
        return range;
    }
}
