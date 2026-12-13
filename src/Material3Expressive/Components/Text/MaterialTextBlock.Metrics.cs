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

    /// <summary>Preserve Avalonia's original line heights and baselines, including leading at both edges.</summary>
    public bool UseNativeLineMetrics
    {
        get => GetValue(UseNativeLineMetricsProperty);
        set => SetValue(UseNativeLineMetricsProperty, value);
    }

    // TypographyTokens use Center / Trim.None. A standalone TextStyle defaults to Proportional / Trim.Both.
    private bool Centered => LineHeight == GetValue(MaterialText.ProjectedLineHeightProperty);
    private readonly record struct LineBox(double NativeTop, double Top, double Height, double Baseline, double DrawBaseline)
    {
        public double Bottom => Top + Height;
    }
    private LineBox[]? _boxes;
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
            var layout = base.CreateTextLayout(text);
            var typeface = new Typeface(FontFamily, FontStyle, FontWeight, FontStretch);
            var overrides = !empty && _textRuns is not { Count: > 0 } && text is not null
                ? FallbackWeights.Resolve(layout, text, null, typeface, [])
                : null;
            if (overrides is not null)
            {
                layout.Dispose();
                layout = LayoutWithFallback();
            }
            TextLayout LayoutWithFallback()
            {
                var size = GetMaxSizeFromConstraint();
                return new TextLayout(text, typeface, FontSize, Foreground,
                    IsMeasureValid ? TextAlignment : TextAlignment.Left, TextWrapping, TextTrimming,
                    TextDecorations, FlowDirection, size.Width, size.Height, LineHeight, LetterSpacing, MaxLines,
                    FontFeatures, overrides);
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
                layout = overrides is null ? base.CreateTextLayout(text) : LayoutWithFallback();
                boxes = MeasureLines(layout, scale, empty);
            }
            _boxes = boxes;
            return layout;
        }
        finally { _constraint = original; }
    }

    private LineBox[]? MeasureLines(TextLayout layout, float scale, bool empty)
    {
        if (UseNativeLineMetrics || LineSpacing != 0 || layout.TextLines.Count == 0) return null;
        var centered = Centered;
        var requested = (float)LineHeight * scale;
        var boxes = new LineBox[layout.TextLines.Count];
        // SkParagraph seeds each untrimmed line with the paragraph's default
        // face. A fallback run can raise its ascent without lowering its descent.
        // The seed distributes leading from the rounded natural font height,
        // while actual shaped runs use their unrounded metrics.
        var defaultSize = (float)FontSize * scale;
        var primary = SkiaTypefaceMetrics.For(new Typeface(FontFamily, FontStyle, FontWeight, FontStretch).GlyphTypeface);
        var defaultA = (float)primary.Ascent * defaultSize;
        var defaultD = (float)primary.Descent * defaultSize;
        var centeredHeight = centered && requested > defaultSize && float.IsFinite(requested);
        var extra = centeredHeight
            ? (requested - MathF.Floor(defaultA + defaultD + (float)primary.Leading * defaultSize + .5f)) / 2
            : 0;

        double nativeTop = 0, top = 0;
        for (var i = 0; i < boxes.Length; i++)
        {
            var line = layout.TextLines[i];
            var ascent = centeredHeight && defaultA > 0 ? defaultA + extra : 0;
            var descent = centeredHeight && defaultA > 0 ? defaultD + extra : 0;
            var found = false;
            foreach (var run in line.TextRuns)
            {
                if (run is ShapedTextRun glyphs)
                {
                    var buffer = glyphs.ShapedBuffer;
                    if (!Include(SkiaTypefaceMetrics.For(buffer.GlyphTypeface), (float)buffer.FontRenderingEmSize * scale))
                        return null;
                    found = true;
                }
                else if (run is DrawableTextRun) return null;
            }
            if (!found && !Include(primary, defaultSize)) return null;

            var height = Math.Floor((double)ascent + descent + .5);
            // Empty paragraphs expose alphabeticBaseline without rounding.
            var baseline = empty ? defaultA + extra : (float)(height - descent);
            // SkParagraph draws at the rounded alphabetic baseline. Its public
            // line metric is rounded height minus descent, which can differ by a pixel.
            var drawBaseline = centeredHeight ? MathUtils.RoundToInt(ascent) : baseline;
            boxes[i] = new LineBox(nativeTop, top, height / scale, baseline / scale, drawBaseline / scale);
            top += height / scale;
            nativeTop += line.Height;

            bool Include(SkiaTypefaceMetrics metrics, float size)
            {
                if (metrics.Ascent <= 0 || size <= 0) return false;
                var a = (float)metrics.Ascent * size;
                var d = (float)metrics.Descent * size;
                var leading = (float)metrics.Leading * size;
                var naturalA = a + leading / 2;
                var naturalD = d + leading / 2;
                var hasHeight = requested > 0 && float.IsFinite(requested);
                var trim = !centered || !hasHeight || requested <= size;
                float runA = naturalA, runD = naturalD;
                if (hasHeight)
                {
                    var h = requested / size * size;
                    if (centered)
                    {
                        var half = (h - a - d) / 2;
                        runA = a + half;
                        runD = d + half;
                    }
                    else
                    {
                        var multiplier = h / (a + d);
                        runA = a * multiplier;
                        runD = d * multiplier;
                    }
                }
                ascent = Math.Max(ascent, trim && i == 0 ? naturalA : runA);
                descent = Math.Max(descent, trim && i == boxes.Length - 1 ? naturalD : runD);
                return true;
            }
        }
        return boxes;
    }

    private Size MeasureParagraph(Size available)
    {
        var measured = base.MeasureOverride(available);
        return _boxes is null ? measured : measured.WithHeight(measured.Height - TextLayout.Height + ParagraphHeight);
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
