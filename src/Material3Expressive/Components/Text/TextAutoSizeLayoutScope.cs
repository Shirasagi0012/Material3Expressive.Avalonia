// AndroidX TextAutoSizeLayoutScope / MultiParagraphLayoutCache.FontSizeSearchScope.
using Avalonia;
using Avalonia.Layout;

namespace Material3Expressive.Components;

/// <summary>A synchronous measurement scope for the currently styled text and inline controls.</summary>
public readonly ref struct TextAutoSizeLayoutScope
{
    private readonly MaterialTextBlock _owner;
    internal TextAutoSizeLayoutScope(MaterialTextBlock owner, Size availableSize, double referenceFontSize)
    {
        _owner = owner;
        AvailableSize = availableSize;
        ReferenceFontSize = referenceFontSize;
    }

    public Size AvailableSize { get; }
    /// <summary>The paragraph font size used to resolve em in this search. Trials do not change it.</summary>
    public double ReferenceFontSize { get; }
    public double Resolve(TextFontSize size) => size.IsEm ? (float)ReferenceFontSize * (float)size.Value : size.Value;

    public double LayoutScale => LayoutHelper.GetLayoutScale(_owner);
    public string Text => _owner.Text ?? _owner.Inlines?.Text ?? string.Empty;

    public TextAutoSizeLayoutResult PerformLayout(double fontSize) => PerformLayout(AvailableSize, fontSize);

    public TextAutoSizeLayoutResult PerformLayout(TextFontSize fontSize) => PerformLayout(AvailableSize, Resolve(fontSize));
    public TextAutoSizeLayoutResult PerformLayout(Size availableSize, TextFontSize fontSize) => PerformLayout(availableSize, Resolve(fontSize));

    /// <summary>Measure the current content at a candidate size under the specified DIP constraints.</summary>
    public TextAutoSizeLayoutResult PerformLayout(Size availableSize, double fontSize)
    {
        if (!(availableSize.Width >= 0 && availableSize.Height >= 0))
            throw new ArgumentOutOfRangeException(nameof(availableSize));
        return _owner.MeasureAtFontSize(availableSize, fontSize);
    }
}

/// <summary>Stable measurements of one trial, independent of subsequent layouts.</summary>
public readonly record struct TextAutoSizeLayoutResult(Size Size, int LineCount,
    bool DidOverflowWidth, bool DidOverflowHeight, bool IsLastLineEllipsized)
{
    public bool HasVisualOverflow => DidOverflowWidth || DidOverflowHeight;
}
