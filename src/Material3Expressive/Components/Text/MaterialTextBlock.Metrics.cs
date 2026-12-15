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
    internal LineHeightStyle LineStyle => MaterialText.GetLineHeightStyle(this) ??
        (LineHeight == GetValue(MaterialText.ProjectedLineHeightProperty) ? LineHeightStyle.Material : LineHeightStyle.Default);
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
            // TextFormatter compares double advances while SkParagraph wraps at float
            // precision. Admit exactly the interval that still rounds to this pixel width.
            if (UseLayoutRounding && !double.IsInteger(LetterSpacing * scale) && TextWrapping != TextWrapping.NoWrap &&
                (float)(original.Width * scale) is > 0 and < float.MaxValue)
            {
                var px = (float)(original.Width * scale);
                var upper = Math.BitDecrement(((double)px + MathF.BitIncrement(px)) / (2 * scale));
                _constraint = _constraint.WithWidth(Math.Max(original.Width, upper));
            }
            var typeface = new Typeface(FontFamily, FontStyle, FontWeight, FontStretch);
            var trimming = TextTrimming == TextTrimming.CharacterEllipsis
                ? new ParagraphEllipsis(GetMaxSizeFromConstraint().Width)
                : TextTrimming;
            var adjust = _textRuns is { Count: > 0 }
                ? _textRuns.Any(run => GlyphSpacing.NeedsAdjustment(run.Text.Span, LetterSpacing))
                : GlyphSpacing.NeedsAdjustment(text.AsSpan(), LetterSpacing);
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
                if (!adjust && styles is null && trimming == TextTrimming) return base.CreateTextLayout(text);
                var size = GetMaxSizeFromConstraint();
                var alignment = IsMeasureValid ? TextAlignment : TextAlignment.Left;
                var defaults = new GenericTextRunProperties(typeface, FontSize, TextDecorations, Foreground, fontFeatures: FontFeatures);
                var paragraph = new GenericTextParagraphProperties(FlowDirection, alignment, true, false,
                    defaults, TextWrapping, LineHeight, 0, LetterSpacing);
                ITextSource source = _textRuns is { Count: > 0 } ? new InlinesTextSource(_textRuns)
                    : styles is null ? new SimpleTextSource(text ?? string.Empty, defaults)
                    : new InlinesTextSource([new TextCharacters(text!, defaults)], styles);
                using var cache = adjust ? new TextRunCache() : null;
                if (cache is not null) GlyphSpacing.Prepare(cache, source, paragraph, maxLines: MaxLines);
                return new TextLayout(source, paragraph, trimming, size.Width, size.Height, MaxLines, cache);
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
                _constraint = _constraint.WithHeight(boxes[count].NativeTop);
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
        UseNativeLineMetrics || LineSpacing != 0 ? null : ParagraphLine.Measure(layout.TextLines,
            new Typeface(FontFamily, FontStyle, FontWeight, FontStretch), FontSize, LineHeight, LineStyle, scale, empty);

    private protected virtual Size MeasureParagraph(Size available)
    {
        var measured = base.MeasureOverride(available);
        if (_boxes is null) return measured;
        // Avalonia caches paragraph width before the vertical truncation pass.
        if (TextTrimming == TextTrimming.CharacterEllipsis && TextLayout.TextLines[^1] is { HasCollapsed: true } last)
            measured = measured.WithWidth(measured.Width + Math.Max(0, last.WidthIncludingTrailingWhitespace - TextLayout.WidthIncludingTrailingWhitespace));
        // Compose sizes a paragraph by rounding *float physical pixels* up. A sum of
        // double advances such as 319.000000238 would otherwise add an entire pixel.
        if (UseLayoutRounding)
        {
            var scale = LayoutHelper.GetLayoutScale(this);
            measured = measured.WithWidth(MathF.Ceiling((float)(measured.Width * scale)) / scale);
        }
        return measured.WithHeight(measured.Height - TextLayout.Height + ParagraphHeight);
    }

    protected override void RenderTextLayout(DrawingContext context, Point origin)
    {
        var shadow = MaterialText.GetShadow(this);
        if (_boxes is null)
        {
            if (shadow is not { HasInk: true })
            {
                base.RenderTextLayout(context, origin);
                return;
            }
            var position = origin;
            foreach (var line in TextLayout.TextLines)
            {
                DrawLine(line, context, position, shadow, native: true);
                position = position.WithY(position.Y + line.Height);
            }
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
        var scale = LayoutHelper.GetLayoutScale(this);
        var width = ParagraphWidth(TextLayout.MaxWidth, scale);
        for (var i = 0; i < _boxes.Length; i++)
        {
            var line = TextLayout.TextLines[i];
            var box = _boxes[i];
            var x = origin.X + GlyphSpacing.LineShift(line, TextLayout.LetterSpacing, width, scale);
            var position = new Point(x, y + box.Top + box.DrawBaseline - line.Baseline);
            DrawLine(line, context, position, shadow);
        }
    }

    internal double ParagraphWidth(double width, double scale) =>
        TextWrapping == TextWrapping.NoWrap && TextTrimming == TextTrimming.None
            ? Math.Max(width, MathF.Ceiling((float)(TextLayout.WidthIncludingTrailingWhitespace * scale)) / scale)
            : width;

    // SkikoParagraphBuilder.toSkDecorationStyle sets gaps=false. Avalonia
    // TextDecoration.Draw always skips ink. Reuse the original shaped glyphs
    // and paint the standard underline exactly once, even for translucent text.
    private void DrawLine(TextLine line, DrawingContext context, Point origin, TextShadow? shadow, bool native = false)
    {
        static bool ContinuousUnderline(TextRun item) =>
            item is ShapedTextRun { Properties.ForegroundBrush: not null, Properties.TextDecorations:
                [{ Location: TextDecorationLocation.Underline, Stroke: null, StrokeThicknessUnit: TextDecorationUnit.FontRecommended,
                   StrokeOffset: 0, StrokeDashArray: null, StrokeLineCap: PenLineCap.Flat }] };

        var drawUnderline = !native && line.TextRuns.Any(ContinuousUnderline) &&
            !line.TextRuns.Any(r => r is DrawableTextRun && r.Properties?.BaselineAlignment != BaselineAlignment.Baseline);
        var backgroundsDrawn = false;
        if (shadow is { HasInk: true })
        {
            backgroundsDrawn = line.TextRuns.Any(r => r is ShapedTextRun { Properties.BackgroundBrush: not null });
            if (backgroundsDrawn)
            {
                foreach (var (run, position) in GlyphDrawing.PositionedRuns(line, origin))
                    if (run is ShapedTextRun { Properties.ForegroundBrush: not null, Properties.BackgroundBrush: { } background } text)
                        context.FillRectangle(background, text.GlyphRun.Bounds.Translate((Vector)position));
            }
            GlyphDrawing.DrawShadow(line, context, origin, shadow, this);
        }

        if (!drawUnderline && !backgroundsDrawn)
        {
            line.Draw(context, origin);
            return;
        }
        foreach (var (run, position) in GlyphDrawing.PositionedRuns(line, origin))
        {
            var underline = drawUnderline && ContinuousUnderline(run);
            if (run is not ShapedTextRun { Properties.ForegroundBrush: { } foreground } text ||
                (!underline && (!backgroundsDrawn || text.Properties.BackgroundBrush is null)))
            {
                run.Draw(context, position);
                continue;
            }
            using var transform = context.PushTransform(Matrix.CreateTranslation(position));
            var glyphs = text.GlyphRun;
            if (!backgroundsDrawn && text.Properties.BackgroundBrush is { } background)
                context.FillRectangle(background, glyphs.Bounds);
            context.DrawGlyphRun(foreground, glyphs);
            if (underline)
            {
                var start = glyphs.BaselineOrigin + new Point(0, text.TextMetrics.UnderlinePosition);
                context.DrawLine(new Pen(foreground, text.TextMetrics.UnderlineThickness),
                    start, start.WithX(start.X + glyphs.Metrics.Width));
            }
            else if (text.Properties.TextDecorations is { } decorations)
            {
                foreach (var decoration in decorations)
                    GlyphDrawing.DrawDecoration(decoration, context, glyphs, text.TextMetrics, foreground);
            }
        }
    }

    internal MaterialTextLayoutEventArgs ArrangedLayout() =>
        new(this, Bounds.Size, _boxes, _minLinesOffset);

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
