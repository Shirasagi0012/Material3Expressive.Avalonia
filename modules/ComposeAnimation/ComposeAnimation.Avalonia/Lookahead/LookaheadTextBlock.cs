using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace ComposeAnimation;

/// <summary>
/// TextBlock with independent target measurement of plain text and formatted inlines.
/// Actual measurement and rendering remain native.
/// </summary>
public class LookaheadTextBlock : TextBlock, ILookaheadConstrainedLayoutNode, ILookaheadTargetInvalidationSource
{
    private event EventHandler? TargetMeasureInvalidated;
    private List<InlineCollection>? _collections;
    private List<Inline>? _inlines;

    event EventHandler? ILookaheadTargetInvalidationSource.TargetMeasureInvalidated
    {
        add
        {
            if (TargetMeasureInvalidated is null) ObserveInlines(Inlines);
            TargetMeasureInvalidated += value;
        }
        remove
        {
            TargetMeasureInvalidated -= value;
            if (TargetMeasureInvalidated is null) StopObservingInlines();
        }
    }

    /// <summary>
    /// Refreshes text measurement after an external dependency changes (for example a font
    /// collection or an in-place FontFeatures edit). Also notifies the target root even if
    /// this control is already measure-invalid. Ordinary animation samples must not call this.
    /// </summary>
    public void InvalidateTargetMeasure()
    {
        VerifyAccess();
        InvalidateTextLayout();
        TargetMeasureInvalidated?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        var p = change.Property;
        if (p == InlinesProperty) RefreshInlineSubscriptions();
        if (p == TextProperty || IsFontProperty(p) || p == TextDecorationsProperty || p == ForegroundProperty ||
            p == FlowDirectionProperty || p == TextAlignmentProperty || p == TextWrappingProperty ||
            p == TextTrimmingProperty || p == LineHeightProperty || p == LineSpacingProperty ||
            p == LetterSpacingProperty || p == MaxLinesProperty || p == PaddingProperty || p == InlinesProperty)
            InvalidateTargetMeasure();
    }

    private static bool IsFontProperty(AvaloniaProperty p) =>
        p == FontFamilyProperty || p == FontSizeProperty || p == FontStyleProperty ||
        p == FontWeightProperty || p == FontStretchProperty || p == FontFeaturesProperty;

    private void RefreshInlineSubscriptions()
    {
        if (TargetMeasureInvalidated is null) return;
        StopObservingInlines();
        ObserveInlines(Inlines);
    }

    // TextBlock's private inline host invalidates the native layout. Target inputs can
    // change when live measure is already dirty, including inside a nested Span.
    private void ObserveInlines(InlineCollection? group)
    {
        if (group is null) return;
        (_collections ??= []).Add(group);
        group.CollectionChanged += InlinesChanged;
        foreach (var inline in group)
        {
            (_inlines ??= []).Add(inline);
            inline.PropertyChanged += InlineChanged;
            if (inline is Span span) ObserveInlines(span.Inlines);
        }
    }

    private void StopObservingInlines()
    {
        if (_collections is not null)
        {
            foreach (var group in _collections) group.CollectionChanged -= InlinesChanged;
            _collections.Clear();
        }
        if (_inlines is not null)
        {
            foreach (var inline in _inlines) inline.PropertyChanged -= InlineChanged;
            _inlines.Clear();
        }
    }

    private void InlinesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        RefreshInlineSubscriptions();
        InvalidateTargetMeasure();
    }

    private void InlineChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        var p = e.Property;
        if (p == Span.InlinesProperty) RefreshInlineSubscriptions();
        if (p == Run.TextProperty || p == Span.InlinesProperty || IsFontProperty(p) ||
            p == Inline.BaselineAlignmentProperty || p == Inline.TextDecorationsProperty)
            InvalidateTargetMeasure();
    }

    IEnumerable<Control> ILookaheadLayoutNode.LookaheadChildren => Array.Empty<Control>();

    Size ILookaheadConstrainedLayoutNode.MeasureLookahead(LookaheadLayoutBuilder builder, LookaheadConstraints constraints)
        => ((ILookaheadLayoutNode)this).MeasureLookahead(builder, constraints.MaxSize);
    Size ILookaheadConstrainedLayoutNode.MeasureApproach(LookaheadConstraints constraints)
        => MeasureOverride(constraints.MaxSize);

    protected override Size MeasureCore(Size availableSize)
        => LookaheadMeasure.TryMeasureCore(this, availableSize, out var desired) ? desired : base.MeasureCore(availableSize);

    protected override void ArrangeCore(Rect finalRect)
    {
        if (LookaheadMeasure.TryArrangeCore(this, finalRect, ArrangeOverride, out var bounds)) Bounds = bounds;
        else base.ArrangeCore(finalRect);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        LookaheadMeasure.Forget(this);
        base.OnDetachedFromVisualTree(e);
    }

    Size ILookaheadLayoutNode.MeasureLookahead(LookaheadLayoutBuilder builder, Size available)
    {
        var padding = UseLayoutRounding
            ? LayoutHelper.RoundLayoutThickness(Padding, LayoutHelper.GetLayoutScale(this)) : Padding;
        var constraint = available.Deflate(padding);
        var properties = new GenericTextRunProperties(
            new Typeface(FontFamily, FontStyle, FontWeight, FontStretch), FontSize,
            TextDecorations, Foreground, fontFeatures: FontFeatures);
        var paragraph = new GenericTextParagraphProperties(FlowDirection, TextAlignment, true, false,
            properties, TextWrapping, LineHeight, 0, LetterSpacing);
        AvaloniaTextLayoutInterop.SetLineSpacing(paragraph, LineSpacing);

        // Do not call base.CreateTextLayout: it consumes the live _constraint/_textRuns and
        // cache. This temporary layout owns its runs; the published snapshot stores geometry
        // only. No target resource depends on subsequent actual Measure/Arrange or disposal.
        ITextSource source;
        if (Inlines is { Count: > 0 } group)
        {
            var runs = new List<TextRun>();
            AppendRuns(group, runs);
            source = new InlinesTextSource(runs);
        }
        else source = new SimpleTextSource(Text ?? "", properties);
        using var layout = new TextLayout(source, paragraph,
            TextTrimming, constraint.Width, constraint.Height, MaxLines);
        return new Size(layout.WidthIncludingTrailingWhitespace, layout.Height).Inflate(padding);
    }

    private static void AppendRuns(InlineCollection group, List<TextRun> runs)
    {
        foreach (var inline in group)
        {
            if (inline is Span span) AppendRuns(span.Inlines, runs);
            else if (inline is InlineUIContainer)
                throw new NotSupportedException("Use a LookaheadBoundary for text with embedded controls.");
            else AvaloniaTextLayoutInterop.BuildTextRun(inline, runs);
        }
    }

    void ILookaheadLayoutNode.ArrangeLookahead(LookaheadLayoutBuilder builder, Rect bounds) { }
}
