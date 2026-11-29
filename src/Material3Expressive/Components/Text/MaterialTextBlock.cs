// Material3 Text.kt and Foundation MinLinesConstrainer.kt, pinned AndroidX baseline.
// Copyright The Android Open Source Project. Licensed under Apache-2.0.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace Material3Expressive.Components;

/// <summary>Results of the final text measure. Dimensions and baselines are in content-local DIP.</summary>
public sealed class MaterialTextLayoutEventArgs : EventArgs
{
    internal MaterialTextLayoutEventArgs(TextLayout layout, Size size)
    {
        Layout = layout;
        Size = size;
        var lines = layout.TextLines;
        LineCount = lines.Count;
        if (LineCount == 0) return;
        FirstBaseline = lines[0].Baseline;
        LastBaseline = lines.Take(LineCount - 1).Sum(line => line.Height) + lines[^1].Baseline;
        IsLastLineEllipsized = lines[^1].HasCollapsed;
    }

    /// <summary>The native layout for synchronous line, glyph and hit-test queries during the callback.
    /// Avalonia owns this instance and may dispose it on its next layout pass.</summary>
    public TextLayout Layout { get; }
    public Size Size { get; }
    public int LineCount { get; }
    public double FirstBaseline { get; }
    public double LastBaseline { get; }
    public bool IsLastLineEllipsized { get; }
}

/// <summary>Material text with a minimum number of lines reserved in layout.</summary>
public class MaterialTextBlock : TextBlock
{
    /// <summary>Raised synchronously after measuring the selected font size and applying minimum lines.</summary>
    public event EventHandler<MaterialTextLayoutEventArgs>? TextLayoutChanged;
    private TextLayout? _reportedLayout;
    private Size _reportedSize;
    private TextLayout? _fittedLayout;
    private Size _fittedConstraint;
    private TextAutoSize? _fittedPolicy;

    public static readonly StyledProperty<int> MinLinesProperty =
        AvaloniaProperty.Register<MaterialTextBlock, int>(nameof(MinLines), 1, validate: value => value >= 1);

    public int MinLines { get => GetValue(MinLinesProperty); set => SetValue(MinLinesProperty, value); }

    private readonly record struct MetricsStyle(Typeface Typeface, double FontSize, double LineHeight,
        double LineSpacing, double LetterSpacing, FontFeatureCollection? Features, FlowDirection Direction, float Scale);
    private MetricsStyle? _metricsStyle;
    private float _firstLine, _lineIncrement;

    public static readonly StyledProperty<TextAutoSize?> AutoSizeProperty =
        AvaloniaProperty.Register<MaterialTextBlock, TextAutoSize?>(nameof(AutoSize));
    public TextAutoSize? AutoSize { get => GetValue(AutoSizeProperty); set => SetValue(AutoSizeProperty, value); }

    private IDisposable? _fontContribution;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == AutoSizeProperty && AutoSize is null)
        {
            _fontContribution?.Dispose();
            _fontContribution = null;
        }
    }

    private void SetFittedSize(double size)
    {
        if (!double.IsFinite(size) || size <= 0) throw new ArgumentOutOfRangeException(nameof(size));
        if (_fontContribution is not null && FontSize == size) return;
        var previous = _fontContribution;
        _fontContribution = SetValue(FontSizeProperty, size, BindingPriority.Animation);
        previous?.Dispose();
    }

    protected override Type StyleKeyOverride => typeof(TextBlock);
    static MaterialTextBlock() => AffectsMeasure<MaterialTextBlock>(MinLinesProperty, AutoSizeProperty);

    protected override Size MeasureOverride(Size availableSize)
    {
        if (MaxLines > 0 && MinLines > MaxLines)
            throw new InvalidOperationException("MinLines must not exceed MaxLines.");
        // Font trials invalidate measure. On the resulting pass the existing final layout already
        // contains the fitted size. Repeating all trials would perpetually invalidate the parent.
        if (AutoSize is { } autoSize && (_fittedPolicy != autoSize || _fittedConstraint != availableSize ||
            !ReferenceEquals(TextLayout, _fittedLayout)))
        {
            if (autoSize.Selector is { } select)
            {
                var previousSize = FontSize;
                var hadContribution = _fontContribution is not null;
                try
                {
                    SetFittedSize(select(new TextAutoSizeLayoutScope(this, availableSize)));
                }
                catch
                {
                    if (hadContribution) SetFittedSize(previousSize);
                    else
                    {
                        _fontContribution?.Dispose();
                        _fontContribution = null;
                    }
                    throw;
                }
            }
            else
            {
                bool Fits(float candidate)
                {
                    var result = MeasureAtFontSize(availableSize, candidate);
                    return TextTrimming == TextTrimming.None ? !result.HasVisualOverflow : !result.IsLastLineEllipsized;
                }
                SetFittedSize(autoSize.Fit((float)LayoutHelper.GetLayoutScale(this), Fits));
            }
        }
        var measured = ApplyMinLines(availableSize, base.MeasureOverride(availableSize));
        _fittedPolicy = AutoSize;
        _fittedConstraint = availableSize;
        _fittedLayout = AutoSize is null ? null : TextLayout;
        if (TextLayoutChanged is { } changed)
        {
            var padding = UseLayoutRounding ? LayoutHelper.RoundLayoutThickness(Padding, LayoutHelper.GetLayoutScale(this)) : Padding;
            var constrained = LayoutHelper.ApplyLayoutConstraints(this, measured);
            // MinLinesConstrainer replaces the incoming minimum height, even for a fixed-height parent.
            if (MinLines > 1) constrained = constrained.WithHeight(measured.Height);
            var size = constrained.Constrain(availableSize).Deflate(padding);
            var layout = TextLayout;
            if (!ReferenceEquals(layout, _reportedLayout) || size != _reportedSize)
            {
                _reportedLayout = layout;
                _reportedSize = size;
                changed(this, new MaterialTextLayoutEventArgs(layout, size));
            }
        }
        return measured;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        // TextBlock rebuilds the native layout for drawing alignment on every arrange.
        var fitted = _fittedLayout is not null && ReferenceEquals(_fittedLayout, TextLayout);
        var reported = _reportedLayout is not null && ReferenceEquals(_reportedLayout, TextLayout);
        var arranged = base.ArrangeOverride(finalSize);
        if (fitted) _fittedLayout = TextLayout;
        if (reported) _reportedLayout = TextLayout;
        return arranged;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _reportedLayout = null;
        _fittedLayout = null;
        base.OnDetachedFromVisualTree(e);
    }

    internal TextAutoSizeLayoutResult MeasureAtFontSize(Size availableSize, double fontSize)
    {
        SetFittedSize(fontSize);
        // Like the final draw, each trial uses the real styled runs and measures embedded controls.
        // Clip needs unrestricted natural height to distinguish overflow from a constrained box.
        var measured = base.MeasureOverride(TextTrimming == TextTrimming.None
            ? availableSize.WithHeight(double.PositiveInfinity) : availableSize);
        var lines = TextLayout.TextLines;
        var sourceLength = _textRuns?.Sum(run => run.Length) ?? Text?.Length ?? 0;
        var omitted = lines.Count > 0 && lines[^1].FirstTextSourceIndex + lines[^1].Length < sourceLength;
        return new(ApplyMinLines(availableSize, measured).Constrain(availableSize), lines.Count, measured.Width > availableSize.Width,
            measured.Height > availableSize.Height || omitted, lines.Count > 0 && lines[^1].HasCollapsed);
    }

    private Size ApplyMinLines(Size availableSize, Size size)
    {
        if (MinLines == 1) return size;

        // Both samples use the paragraph's base style, independently of the actual text and spans.
        var scale = (float)LayoutHelper.GetLayoutScale(this);
        var style = new MetricsStyle(new Typeface(FontFamily, FontStyle, FontWeight, FontStretch),
            FontSize, LineHeight, LineSpacing, LetterSpacing, FontFeatures, FlowDirection, scale);
        if (_metricsStyle != style)
        {
            var run = new GenericTextRunProperties(style.Typeface, FontSize, fontFeatures: FontFeatures);
            var paragraph = new GenericTextParagraphProperties(FlowDirection, TextAlignment.Left, true, false,
                run, TextWrapping.NoWrap, LineHeight, 0, LetterSpacing);
            const string sample = "HHHHHHHHHH";
            using var one = new TextLayout(new SimpleTextSource(sample, run), paragraph);
            using var two = new TextLayout(new SimpleTextSource(sample + "\n" + sample, run), paragraph);
            // Avalonia adds LineSpacing to each formatted line after applying LineHeight.
            _firstLine = (float)(one.Height + LineSpacing) * scale;
            _lineIncrement = (float)(two.Height + 2 * LineSpacing) * scale - _firstLine;
            _metricsStyle = style;
        }
        var pixels = Math.Clamp(MathF.Floor(_firstLine + _lineIncrement * (MinLines - 1) + .5f), 0, int.MaxValue);
        var padding = UseLayoutRounding ? LayoutHelper.RoundLayoutThickness(Padding, scale) : Padding;
        var height = Math.Min(availableSize.Height, pixels / scale + padding.Top + padding.Bottom);
        return new Size(size.Width, Math.Max(size.Height, height));
    }
}
