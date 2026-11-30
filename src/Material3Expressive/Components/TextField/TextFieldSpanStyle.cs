using Avalonia.Media;

namespace Material3Expressive.Components;

/// <summary>Character-level overrides for a range of formatted display text. Unset properties inherit.</summary>
public sealed record TextFieldSpanStyle
{
    public FontWeight? FontWeight { get; init; }
    public Color? Foreground { get; init; }
}

internal readonly record struct TextFieldStyleRange(TextFieldSpanStyle Style, int Start, int End);
