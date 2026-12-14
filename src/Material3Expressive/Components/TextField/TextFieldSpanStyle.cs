// SpanStyle, TrackedRange and ExpandPolicy at the fixed Foundation baseline. Apache-2.0.
using System.Text.Json;
using System.Text.Json.Serialization;
using Avalonia.Input.TextInput;
using Avalonia.Media;

namespace Material3Expressive.Components;

/// <summary>Character-level overrides. Unset properties inherit from earlier spans or the editor.</summary>
public sealed record TextFieldSpanStyle
{
    public FontWeight? FontWeight { get; init; }

    [JsonConverter(typeof(ArgbConverter))]
    public Color? Foreground { get; init; }

    internal bool IsEffective => FontWeight.HasValue || Foreground.HasValue;

    // Color has read-only channels. The default struct deserializer would silently restore transparent black.
    private sealed class ArgbConverter : JsonConverter<Color?>
    {
        public override Color? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            reader.TokenType == JsonTokenType.Null ? null : Color.FromUInt32(reader.GetUInt32());

        public override void Write(Utf8JsonWriter writer, Color? value, JsonSerializerOptions options)
        {
            if (value is { } color) writer.WriteNumberValue(color.ToUInt32());
            else writer.WriteNullValue();
        }
    }
}

/// <summary>Which boundary insertions join the span. Insertions strictly inside always join it.</summary>
public enum TextFieldStyleExpansion { InsideOnly, AtStart, AtEnd, AtBoth }

/// <summary>One style on a nonempty half-open UTF-16 range in a committed draft.</summary>
public readonly record struct TextFieldStyleRange(TextFieldSpanStyle Style, int Start, int End,
    TextFieldStyleExpansion Expansion = TextFieldStyleExpansion.AtEnd)
{
    internal bool Intersects(TextSelection query, int length)
    {
        var left = Math.Clamp(Math.Min(query.Start, query.End), 0, length);
        var right = Math.Clamp(Math.Max(query.Start, query.End), 0, length);
        return left < End && (left == right ? Start <= left : Start < right);
    }
}

/// <summary>A live span belonging to a single editing callback. After removal or completion it is inert.</summary>
public sealed class TrackedTextFieldStyle
{
    private TextFieldBuffer? _buffer;
    internal TextFieldStyleRange Value;

    internal TrackedTextFieldStyle(TextFieldBuffer buffer, TextFieldStyleRange value) =>
        (_buffer, Value) = (buffer, value);

    internal void Invalidate() => _buffer = null;
    public bool IsValid => _buffer is not null;

    public TextSelection Range
    {
        get => IsValid ? new(Value.Start, Value.End) : default;
        set
        {
            if (_buffer is null) return;
            if (value.Start < 0 || value.End > _buffer.Length || value.Start >= value.End)
                throw new ArgumentOutOfRangeException(nameof(value));
            Value = Value with { Start = value.Start, End = value.End };
        }
    }

    public TextFieldSpanStyle Style
    {
        get => IsValid ? Value.Style : new();
        set
        {
            if (!IsValid) return;
            ArgumentNullException.ThrowIfNull(value);
            Value = Value with { Style = value };
        }
    }

    public TextFieldStyleExpansion Expansion
    {
        get => IsValid ? Value.Expansion : TextFieldStyleExpansion.InsideOnly;
        set
        {
            if (!IsValid) return;
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
            Value = Value with { Expansion = value };
        }
    }
}
