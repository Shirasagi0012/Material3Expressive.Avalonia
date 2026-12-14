// Material3 Text.kt and Foundation MinLinesConstrainer.kt, pinned AndroidX baseline.
// Copyright The Android Open Source Project. Licensed under Apache-2.0.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Utilities;
using Material3Expressive.Foundation.Typography;

namespace Material3Expressive.Components;

/// <summary>Results of the final text measure. Dimensions and baselines are in content-local DIP.</summary>
public sealed class MaterialTextLayoutEventArgs : EventArgs
{
    internal MaterialTextLayoutEventArgs(TextLayout layout, Size size, (double First, double Last)? baselines = null)
    {
        Layout = layout;
        Size = size;
        var lines = layout.TextLines;
        LineCount = lines.Count;
        if (LineCount == 0) return;
        (FirstBaseline, LastBaseline) = baselines ??
            (lines[0].Baseline, lines.Take(LineCount - 1).Sum(line => line.Height) + lines[^1].Baseline);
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
public partial class MaterialTextBlock : TextBlock, IWeakEventSubscriber<AvaloniaPropertyChangedEventArgs>, IMaterialTextBaselineProvider
{
    // SkikoText.nonAndroid.kt uses grayscale antialiasing on every desktop backend.
    public MaterialTextBlock() => TextOptions.SetTextRenderingMode(this, TextRenderingMode.Antialias);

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
        double LineSpacing, double LetterSpacing, FontFeatureCollection? Features, FlowDirection Direction, float Scale, bool Native, bool Centered);
    private MetricsStyle? _metricsStyle;
    private float _firstLine, _lineIncrement;

    public static readonly StyledProperty<TextAutoSize?> AutoSizeProperty =
        AvaloniaProperty.Register<MaterialTextBlock, TextAutoSize?>(nameof(AutoSize));
    public TextAutoSize? AutoSize { get => GetValue(AutoSizeProperty); set => SetValue(AutoSizeProperty, value); }

    private IDisposable? _fontContribution;
    private double _styleFontSize;
    private bool _settingFittedFont;
    private double? _coercedFontSize;
    private AvaloniaObject? _fontParent;

    private double StyleFontSize => GetBaseValue(FontSizeProperty) is { HasValue: true } local
        ? _coercedFontSize.HasValue ? _styleFontSize : local.Value
        : InheritanceParent?.GetValue(FontSizeProperty) ?? FontSizeProperty.GetDefaultValue(this);

    private void WatchFontParent(AvaloniaObject? parent)
    {
        if (_fontParent == parent) return;
        if (_fontParent is { } old) WeakEvents.AvaloniaPropertyChanged.Unsubscribe(old, this);
        _fontParent = parent;
        if (parent is not null) WeakEvents.AvaloniaPropertyChanged.Subscribe(parent, this);
    }

    void IWeakEventSubscriber<AvaloniaPropertyChangedEventArgs>.OnEvent(object? sender, WeakEvent ev, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == FontSizeProperty) InvalidateReferenceSize();
    }

    private void InvalidateReferenceSize()
    {
        if (_fittedPolicy is not { UsesReferenceSize: true } || StyleFontSize == _styleFontSize) return;
        _fittedLayout = null;
        InvalidateMeasure();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == UseNativeLineMetricsProperty || change.Property == MaterialText.ProjectedLineHeightProperty)
            InvalidateTextLayout();
        if (change.Property == AutoSizeProperty && AutoSize is null)
        {
            WatchFontParent(null);
            ReleaseFontSize();
        }
    }

    private void ReleaseFontSize()
    {
        _fontContribution?.Dispose();
        _fontContribution = null;
        if (_coercedFontSize.HasValue)
        {
            _coercedFontSize = null;
            CoerceValue(FontSizeProperty);
        }
    }

    private void SetFittedSize(double size)
    {
        if (!double.IsFinite(size) || size <= 0) throw new ArgumentOutOfRangeException(nameof(size));
        var coerceLocal = GetBaseValue(FontSizeProperty).HasValue && AutoSize is { UsesReferenceSize: true };
        if (FontSize == size && (coerceLocal ? _coercedFontSize == size : _fontContribution is not null)) return;
        _settingFittedFont = true;
        try
        {
            if (coerceLocal)
            {
                _fontContribution?.Dispose();
                _fontContribution = null;
                _coercedFontSize = size;
                CoerceValue(FontSizeProperty);
            }
            else
            {
                if (_coercedFontSize.HasValue)
                {
                    _coercedFontSize = null;
                    CoerceValue(FontSizeProperty);
                }
                var previous = _fontContribution;
                _fontContribution = SetValue(FontSizeProperty, size, BindingPriority.Animation);
                previous?.Dispose();
            }
        }
        finally { _settingFittedFont = false; }
    }

    protected override Type StyleKeyOverride => typeof(TextBlock);
    static MaterialTextBlock()
    {
        AffectsMeasure<MaterialTextBlock>(MinLinesProperty, AutoSizeProperty);
        // An active animation-priority fit masks base FontSize notifications.
        // Metadata sees local/style candidates before Avalonia stores the new base value.
        FontSizeProperty.OverrideMetadata<MaterialTextBlock>(new StyledPropertyMetadata<double>(FontSizeProperty.GetDefaultValue(typeof(TextBlock)), coerce: (owner, value) =>
        {
            var block = (MaterialTextBlock)owner;
            if (block._settingFittedFont) return block._coercedFontSize ?? value;
            block._coercedFontSize = null;
            if (block._fittedPolicy is { UsesReferenceSize: true })
            {
                block._fittedLayout = null;
                block.InvalidateMeasure();
            }
            return value;
        }));
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (MaxLines > 0 && MinLines > MaxLines)
            throw new InvalidOperationException("MinLines must not exceed MaxLines.");
        // Font trials invalidate measure. On the resulting pass the existing final layout already
        // contains the fitted size. Repeating all trials would perpetually invalidate the parent.
        WatchFontParent(AutoSize is { UsesReferenceSize: true }
            ? InheritanceParent : null);
        if (AutoSize is { } autoSize && (_fittedPolicy != autoSize || _fittedConstraint != availableSize ||
            !ReferenceEquals(TextLayout, _fittedLayout)))
        {
            // MultiParagraphLayoutCache retains its fitted style across a constraints-only
            // pass and resets it when a new text/style is supplied.
            var styleSize = StyleFontSize;
            var referenceSize = _fittedPolicy == autoSize && _styleFontSize == styleSize && _fittedLayout is not null
                && ReferenceEquals(TextLayout, _fittedLayout) ? FontSize : styleSize;
            _styleFontSize = styleSize;
            if (autoSize.Selector is { } select)
            {
                var previousSize = FontSize;
                var hadContribution = _fontContribution is not null || _coercedFontSize.HasValue;
                try
                {
                    SetFittedSize(select(new TextAutoSizeLayoutScope(this, availableSize, referenceSize)));
                }
                catch
                {
                    if (hadContribution) SetFittedSize(previousSize);
                    else ReleaseFontSize();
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
                SetFittedSize(autoSize.Fit((float)LayoutHelper.GetLayoutScale(this), Fits, (float)referenceSize));
            }
        }
        var measured = ApplyMinLines(availableSize, MeasureParagraph(availableSize));
        _minLinesOffset = 0;
        var constrained = LayoutHelper.ApplyLayoutConstraints(this, measured).Constrain(availableSize);
        if (MinLines > 1)
        {
            // MinLinesConstrainer replaces the incoming minimum. A fixed-size parent still
            // centers that smaller measured placeable, using integer division in pixels.
            if (_boxes is not null && constrained.Height > measured.Height)
            {
                var scale = LayoutHelper.GetLayoutScale(this);
                _minLinesOffset = Math.Truncate((constrained.Height - measured.Height) * scale / 2) / scale;
            }
            constrained = constrained.WithHeight(Math.Min(availableSize.Height, measured.Height));
        }
        _fittedPolicy = AutoSize;
        _fittedConstraint = availableSize;
        _fittedLayout = AutoSize is null ? null : TextLayout;
        if (TextLayoutChanged is { } changed)
        {
            var padding = UseLayoutRounding ? LayoutHelper.RoundLayoutThickness(Padding, LayoutHelper.GetLayoutScale(this)) : Padding;
            var size = constrained.Deflate(padding);
            var layout = TextLayout;
            if (!ReferenceEquals(layout, _reportedLayout) || size != _reportedSize)
            {
                _reportedLayout = layout;
                _reportedSize = size;
                changed(this, new MaterialTextLayoutEventArgs(layout, size, DisplayBaselines));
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
        var measured = MeasureParagraph(TextTrimming == TextTrimming.None
            ? availableSize.WithHeight(double.PositiveInfinity) : availableSize);
        var lines = TextLayout.TextLines;
        var sourceLength = _textRuns?.Sum(run => run.Length) ?? Text?.Length ?? 0;
        var collapsed = lines.Count > 0 && lines[^1].HasCollapsed;
        // A collapsed line can retain the full source length, including characters hidden
        // behind its ellipsis. Its displayed width alone cannot establish a successful fit.
        var omitted = collapsed || lines.Count > 0 && lines[^1].FirstTextSourceIndex + lines[^1].Length < sourceLength;
        return new(ApplyMinLines(availableSize, measured).Constrain(availableSize), lines.Count, measured.Width > availableSize.Width,
            measured.Height > availableSize.Height || omitted, collapsed);
    }

    private Size ApplyMinLines(Size availableSize, Size size)
    {
        if (MinLines == 1) return size;

        // Both samples use the paragraph's base style, independently of the actual text and spans.
        var scale = (float)LayoutHelper.GetLayoutScale(this);
        var style = new MetricsStyle(new Typeface(FontFamily, FontStyle, FontWeight, FontStretch),
            FontSize, LineHeight, LineSpacing, LetterSpacing, FontFeatures, FlowDirection, scale, UseNativeLineMetrics, Centered);
        if (_metricsStyle != style)
        {
            var run = new GenericTextRunProperties(style.Typeface, FontSize, fontFeatures: FontFeatures);
            var paragraph = new GenericTextParagraphProperties(FlowDirection, TextAlignment.Left, true, false,
                run, TextWrapping.NoWrap, LineHeight, 0, LetterSpacing);
            const string sample = "HHHHHHHHHH";
            using var one = new TextLayout(new SimpleTextSource(sample, run), paragraph);
            using var two = new TextLayout(new SimpleTextSource(sample + "\n" + sample, run), paragraph);
            // Each paragraph rounds its first and last lines independently before subtraction.
            _firstLine = SampleHeight(one, 1);
            _lineIncrement = SampleHeight(two, 2) - _firstLine;
            float SampleHeight(TextLayout layout, int count) => (float)(MeasureLines(layout, scale, empty: false)
                is { Length: > 0 } lines ? lines[^1].Bottom : layout.Height + count * LineSpacing) * scale;
            _metricsStyle = style;
        }
        var pixels = Math.Clamp(MathF.Floor(_firstLine + _lineIncrement * (MinLines - 1) + .5f), 0, int.MaxValue);
        var padding = UseLayoutRounding ? LayoutHelper.RoundLayoutThickness(Padding, scale) : Padding;
        var height = Math.Min(availableSize.Height, pixels / scale + padding.Top + padding.Bottom);
        return new Size(size.Width, Math.Max(size.Height, height));
    }
}
