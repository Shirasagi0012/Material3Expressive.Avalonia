using Avalonia;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Material3Expressive.Foundation;
using Material3Expressive.Foundation.Typography;

namespace Material3Expressive.Components;

public partial class MaterialTextBlock
{
    public static readonly StyledProperty<bool> UseNativeLineMetricsProperty =
        AvaloniaProperty.Register<MaterialTextBlock, bool>(nameof(UseNativeLineMetrics));

    /// <summary>Preserve Avalonia's line heights, baselines and native character ellipsis placement.</summary>
    public bool UseNativeLineMetrics
    {
        get => GetValue(UseNativeLineMetricsProperty);
        set => SetValue(UseNativeLineMetricsProperty, value);
    }

    // TypographyTokens use Center / Trim.None. A standalone TextStyle defaults to Proportional / Trim.Both.
    private bool Centered => LineHeight == GetValue(MaterialText.ProjectedLineHeightProperty);
    private ParagraphLine[]? _boxes;
    private double _minLinesOffset;
    private (double First, double Last)? DisplayBaselines => _boxes is { Length: > 0 } lines
        ? (lines[0].Baseline, lines[^1].Top + lines[^1].Baseline) : null;
    internal double ParagraphHeight => _boxes is { Length: > 0 } lines ? lines[^1].Bottom : TextLayout.Height;

    // TextBlock normally constrains a paragraph using native line heights before drawing it.
    // The untrimmed fourth line would be dropped again when arranging a correctly trimmed height.
    protected override TextLayout CreateTextLayout(string? text)
    {
        _boxes = null;
        if (UseNativeLineMetrics || LineSpacing != 0 || _textRuns?.Any(run => run is DrawableTextRun) == true)
            return base.CreateTextLayout(text);
        var original = _constraint;
        var scale = (float)LayoutHelper.GetLayoutScale(this);
        var empty = string.IsNullOrEmpty(text) && _textRuns is not { Count: > 0 };
        try
        {
            // Like SkikoParagraph, impose MaxLines first. Clip is a paint constraint.
            _constraint = original.WithHeight(double.PositiveInfinity);
            var typeface = new Typeface(FontFamily, FontStyle, FontWeight, FontStretch);
            var trimming = TextTrimming == TextTrimming.CharacterEllipsis
                ? new ParagraphEllipsis(GetMaxSizeFromConstraint().Width)
                : TextTrimming;
            var layout = Format();
            var overrides = !empty && _textRuns is not { Count: > 0 } && text is not null
                ? FallbackWeights.Resolve(layout, text, null, typeface, [])
                : null;
            if (overrides is not null)
            {
                layout.Dispose();
                layout = Format(overrides);
            }

            TextLayout Format(IReadOnlyList<Avalonia.Utilities.ValueSpan<TextRunProperties>>? styles = null)
            {
                if (styles is null && trimming == TextTrimming) return base.CreateTextLayout(text);
                var size = GetMaxSizeFromConstraint();
                var alignment = IsMeasureValid ? TextAlignment : TextAlignment.Left;
                if (_textRuns is not { Count: > 0 })
                    return new TextLayout(text, typeface, FontSize, Foreground, alignment, TextWrapping, trimming,
                        TextDecorations, FlowDirection, size.Width, size.Height, LineHeight, LetterSpacing, MaxLines,
                        FontFeatures, styles);
                var defaults = new GenericTextRunProperties(typeface, FontSize, TextDecorations, Foreground, fontFeatures: FontFeatures);
                var paragraph = new GenericTextParagraphProperties(FlowDirection, alignment, true, false,
                    defaults, TextWrapping, LineHeight, 0, LetterSpacing);
                return new TextLayout(new InlinesTextSource(_textRuns), paragraph, trimming, size.Width, size.Height, MaxLines);
            }

            var boxes = MeasureLines(layout, scale, empty);
            if (boxes is null && double.IsFinite(original.Height))
            {
                layout.Dispose();
                _constraint = original;
                return base.CreateTextLayout(text);
            }
            if (TextTrimming != TextTrimming.None && boxes is { Length: > 1 } && boxes[^1].Bottom > original.Height)
            {
                var count = Math.Max(1, Array.FindIndex(boxes, line => line.Bottom > original.Height));
                // Let Avalonia collapse its own last visible line at the equivalent native boundary.
                _constraint = original.WithHeight(boxes[count].NativeTop);
                layout.Dispose();
                layout = Format(overrides);
                boxes = MeasureLines(layout, scale, empty);
            }
            _boxes = boxes;
            return layout;
        }
        finally { _constraint = original; }
    }

    private ParagraphLine[]? MeasureLines(TextLayout layout, float scale, bool empty) =>
        UseNativeLineMetrics || LineSpacing != 0 ? null : ParagraphLine.Measure(layout,
            new Typeface(FontFamily, FontStyle, FontWeight, FontStretch), FontSize, LineHeight, Centered, scale, empty);

    private Size MeasureParagraph(Size available)
    {
        var measured = base.MeasureOverride(available);
        if (_boxes is null) return measured;
        // Avalonia caches paragraph width before the vertical truncation pass.
        if (TextTrimming == TextTrimming.CharacterEllipsis && TextLayout.TextLines[^1] is { HasCollapsed: true } last)
            measured = measured.WithWidth(measured.Width + Math.Max(0, last.WidthIncludingTrailingWhitespace - TextLayout.WidthIncludingTrailingWhitespace));
        return measured.WithHeight(measured.Height - TextLayout.Height + ParagraphHeight);
    }

    protected override void RenderTextLayout(DrawingContext context, Point origin)
    {
        if (_boxes is null)
        {
            base.RenderTextLayout(context, origin);
            return;
        }
        // TextBlock has already aligned a potentially taller, untrimmed native paragraph.
        var shift = Math.Min(0, Bounds.Height - ParagraphHeight) - Math.Min(0, Bounds.Height - TextLayout.Height);
        var y = origin.Y + _minLinesOffset + (VerticalAlignment switch
        {
            VerticalAlignment.Center => shift / 2,
            VerticalAlignment.Bottom => shift,
            _ => 0
        });
        for (var i = 0; i < _boxes.Length; i++)
        {
            var line = TextLayout.TextLines[i];
            var box = _boxes[i];
            line.Draw(context, new Point(origin.X, y + box.Top + box.DrawBaseline - line.Baseline));
        }
    }

    internal Rect ToDisplayBounds(Rect nativeBounds)
    {
        if (_boxes is null) return nativeBounds;
        // HitTestTextRange returns the exact accumulated native line top, including bidi fragments.
        var start = 0;
        var end = _boxes.Length - 1;
        while (start < end)
        {
            var middle = (start + end) / 2;
            if (_boxes[middle].NativeTop < nativeBounds.Top) start = middle + 1;
            else end = middle;
        }
        var box = _boxes[start];
        return new Rect(nativeBounds.X, box.Top + _minLinesOffset, nativeBounds.Width, box.Height);
    }

    (int First, int Last) IMaterialTextBaselineProvider.ReadTextBaselines(double scale, double top)
    {
        var lines = TextLayout.TextLines;
        if (lines.Count == 0) return (int.MinValue, int.MinValue);
        var (first, last) = DisplayBaselines ??
            (lines[0].Baseline, lines.Take(lines.Count - 1).Sum(line => line.Height) + lines[^1].Baseline);
        var y = top + _minLinesOffset + (UseLayoutRounding ? LayoutHelper.RoundLayoutThickness(Padding, scale) : Padding).Top;
        return (MathUtils.DipToPx((float)(y + first), (float)scale), MathUtils.DipToPx((float)(y + last), (float)scale));
    }
}
