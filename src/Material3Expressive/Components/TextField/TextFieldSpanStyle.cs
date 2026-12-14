// SpanStyle, TrackedRange and ExpandPolicy at the fixed Foundation baseline. Apache-2.0.
using System.Text.Json;
using System.Text.Json.Serialization;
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
    TextFieldStyleExpansion Expansion = TextFieldStyleExpansion.AtEnd);

/// <summary>A character style belonging to one editing callback.</summary>
public sealed class TrackedTextFieldStyle : TrackedTextFieldRange
{
    private TextFieldSpanStyle _style;

    internal TrackedTextFieldStyle(TextFieldBuffer buffer, TextFieldStyleRange value)
        : base(buffer, value.Start, value.End, value.Expansion) => _style = value.Style;

    internal TextFieldStyleRange Value => new(_style, Start, End, Policy);

    public TextFieldSpanStyle Style
    {
        get => IsValid ? _style : new();
        set { if (IsValid) _style = value ?? throw new ArgumentNullException(nameof(value)); }
    }
}
