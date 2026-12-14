using Avalonia.Media;
using Material3Expressive.Foundation.Typography;

namespace Material3Expressive.Components;

/// <summary>A paragraph boundary and any overrides to apply inside it. Line height is in DIPs.</summary>
public sealed record TextFieldParagraphStyle
{
    public TextAlignment? Alignment
    {
        get;
        init => field = value is { } alignment && !Enum.IsDefined(alignment)
            ? throw new ArgumentOutOfRangeException(nameof(value)) : value;
    }

    public FlowDirection? Direction
    {
        get;
        init => field = value is { } direction && !Enum.IsDefined(direction)
            ? throw new ArgumentOutOfRangeException(nameof(value)) : value;
    }

    public LineHeightStyle? LineHeightStyle { get; init; }

    public double? LineHeight
    {
        get;
        init => field = value is { } height && (!double.IsFinite(height) || height < 0)
            ? throw new ArgumentOutOfRangeException(nameof(value)) : value;
    }
}

/// <summary>One nonempty half-open paragraph range in a committed draft.</summary>
public readonly record struct TextFieldParagraphRange(TextFieldParagraphStyle Style, int Start, int End,
    TextFieldStyleExpansion Expansion = TextFieldStyleExpansion.AtEnd);

/// <summary>A paragraph style belonging to one editing callback.</summary>
public sealed class TrackedTextFieldParagraph : TrackedTextFieldRange
{
    private TextFieldParagraphStyle _style;

    internal TrackedTextFieldParagraph(TextFieldBuffer buffer, TextFieldParagraphRange value)
        : base(buffer, value.Start, value.End, value.Expansion) => _style = value.Style;

    internal TextFieldParagraphRange Value => new(_style, Start, End, Policy);

    public TextFieldParagraphStyle Style
    {
        get => IsValid ? _style : new();
        set { if (IsValid) _style = value ?? throw new ArgumentNullException(nameof(value)); }
    }
}
