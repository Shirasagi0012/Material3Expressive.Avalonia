// TextFieldBuffer.TrackedRange and ExpandPolicy at the fixed Foundation baseline. Apache-2.0.
using Avalonia.Input.TextInput;

namespace Material3Expressive.Components;

/// <summary>A live UTF-16 range. After removal or completion of the edit it is inert.</summary>
public abstract class TrackedTextFieldRange
{
    private TextFieldBuffer? _buffer;
    internal int Start, End;
    internal TextFieldStyleExpansion Policy;

    private protected TrackedTextFieldRange(TextFieldBuffer buffer, int start, int end, TextFieldStyleExpansion expansion) =>
        (_buffer, Start, End, Policy) = (buffer, start, end, expansion);

    internal void Invalidate() => _buffer = null;
    public bool IsValid => _buffer is not null;

    public TextSelection Range
    {
        get => IsValid ? new(Start, End) : default;
        set
        {
            if (_buffer is null) return;
            if (value.Start < 0 || value.End > _buffer.Length || value.Start >= value.End)
                throw new ArgumentOutOfRangeException(nameof(value));
            (Start, End) = (value.Start, value.End);
        }
    }

    public TextFieldStyleExpansion Expansion
    {
        get => IsValid ? Policy : TextFieldStyleExpansion.InsideOnly;
        set
        {
            if (!IsValid) return;
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
            Policy = value;
        }
    }
}
