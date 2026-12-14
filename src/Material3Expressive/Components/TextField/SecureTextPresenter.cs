using Avalonia.Controls.Presenters;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Utilities;
using Material3Expressive.Foundation;
using Material3Expressive.Foundation.Typography;

namespace Material3Expressive.Components;

// The editor owns reveal timing. The formatter sees only projected glyphs and source offsets.
internal interface IPasswordProjection
{
    bool UnderlinePreedit { get; }
    void PreeditChanged(string? text);
    (string Text, List<int>? Offsets) ProjectPassword(string source, int caretIndex, string? preeditText);
}

// The shared TextField template uses native layout unless password, line or output projection is needed.
internal sealed partial class SecureTextPresenter : TextPresenter
{
    protected override Type StyleKeyOverride => typeof(TextPresenter);
    internal void RefreshDisplay() => InvalidateTextLayout();

    protected override void InvalidateTextLayout()
    {
        _displayedText = string.Empty;
        base.InvalidateTextLayout();
    }

    // A field keeps its role's line-height policy when local font values change.
    // A standalone TextStyle has no projected role and trims the outer leading.
    internal LineHeightStyle? LineStyle => MaterialText.GetLineHeightStyle(this) ??
        (double.IsFinite(GetValue(MaterialText.ProjectedLineHeightProperty)) ? null : LineHeightStyle.Default);
    internal bool IsDisplayEmpty => TemplatedParent is StateTextField { HasFormattedOutput: true }
        && (PasswordChar == default || RevealPassword) ? _displayedText.Length == 0
        : string.IsNullOrEmpty(Text) && string.IsNullOrEmpty(PreeditText);

    internal string DisplayedText { get { _ = TextLayout; return _displayedText; } }
    private string _displayedText = string.Empty;
    private TextFieldState? _projectionState;
    private Action<TextFieldBuffer>? _projectionOutput;
    private bool _projectSingleLine;

    protected override void OnPropertyChanged(Avalonia.AvaloniaPropertyChangedEventArgs change)
    {
        if (change.Property == PreeditTextProperty && TemplatedParent is IPasswordProjection owner)
            owner.PreeditChanged(PreeditText);
        base.OnPropertyChanged(change);
        if (change.Property == MaterialText.ShadowProperty)
        {
            if (IsMeasureValid)
                EditorTextLine.SetShadow(TextLayout, MaterialText.GetShadow(this) is { HasInk: true } ? this : null);
            InvalidateVisual();
        }
        if (change.Property == MaterialText.ProjectedLineHeightProperty || change.Property == MaterialText.LineHeightStyleProperty)
            RefreshDisplay();
        if (change.Property == TemplatedParentProperty || change.Property == EditorSelectionBrushProperty ||
            change.Property == EditorCaretBrushProperty)
        {
            SetCurrentValue(SelectionBrushProperty, DrawsEditingVisuals ? null : EditorSelectionBrush);
            SetCurrentValue(CaretBrushProperty, DrawsEditingVisuals && EditorCaretBrush is not null
                ? Brushes.Transparent : EditorCaretBrush);
        }
    }

    protected override void OnDetachedFromVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        _projectionState = null;
        RefreshDisplay();
        base.OnDetachedFromVisualTree(e);
    }

    protected override void ArrangeCore(Avalonia.Rect finalRect)
    {
        // TextFieldImpl wraps the editor in MinTextLineHeight.wrapContentHeight.
        // Align its actual box so the caret, IME and hit testing share the same origin.
        if (DrawsEditingVisuals && VerticalAlignment == VerticalAlignment.Center && DesiredSize.Height < finalRect.Height)
        {
            var offset = MathUtils.CenterOffset(finalRect.Height, DesiredSize.Height, LayoutHelper.GetLayoutScale(this));
            finalRect = finalRect.WithY(finalRect.Y + offset).WithHeight(DesiredSize.Height);
        }
        base.ArrangeCore(finalRect);
    }

    protected override Avalonia.Size ArrangeOverride(Avalonia.Size finalSize)
    {
        // Avalonia 12.1.5 rounds a changed paragraph constraint up to a whole
        // DIP during arrange. At fractional DIP widths that moves right-aligned
        // text and the IME caret past the same physical edge. Reuse the native
        // measurement path to set the exact constraint before it compares widths.
        var width = finalSize.Width;
        if (width > 0 && width != Math.Ceiling(width) && TextLayout.MaxWidth != width)
            base.MeasureOverride(new Avalonia.Size(width, double.PositiveInfinity));
        return base.ArrangeOverride(finalSize);
    }

    protected override TextLayout CreateTextLayout()
    {
        var layout = LayoutEditorText(out var displayText, out var paragraphs, out var sourceOffsets);
        if (DrawsEditingVisuals) EditorTextLine.Install(layout, this, displayText, paragraphs, sourceOffsets);
        if (MaterialText.GetShadow(this) is { HasInk: true })
            EditorTextLine.SetShadow(layout, this);
        return layout;
    }

    private TextLayout LayoutEditorText(out string? displayText, out TextFieldParagraphLayout? paragraphLayout,
        out List<int>? sourceOffsets)
    {
        sourceOffsets = null;
        displayText = null;
        paragraphLayout = null;
        var owner = TemplatedParent as IPasswordProjection;
        var outputField = TemplatedParent as StateTextField;
        if (outputField?.HasFormattedOutput != true || PasswordChar != default && !RevealPassword) outputField = null;
        // BasicTextField remembers the transformation by editing state. LineLimits
        // immediately changes layout and input, but is not itself a remember key.
        if (TemplatedParent is StateTextField field && (!ReferenceEquals(_projectionState, field.EditingState)
            || _projectionOutput != field.OutputTransformation))
        {
            _projectionState = field.EditingState;
            _projectionOutput = field.OutputTransformation;
            _projectSingleLine = field.LineLimits.IsSingleLine;
        }
        var hasLineBreaks = _projectionState is not null && (PasswordChar == default || RevealPassword)
            && ((Text?.IndexOfAny(['\r', '\n']) ?? -1) >= 0 || (PreeditText?.IndexOfAny(['\r', '\n']) ?? -1) >= 0);
        var projectBreaks = hasLineBreaks && _projectSingleLine;
        var limitToFirstLine = hasLineBreaks && TemplatedParent is StateTextField { LineLimits.IsSingleLine: true };
        var plain = owner is null && outputField is null && !projectBreaks && !limitToFirstLine;
        if (plain && (PasswordChar != default && !RevealPassword ||
            !GlyphSpacing.NeedsAdjustment(Text.AsSpan(), LetterSpacing) &&
            !GlyphSpacing.NeedsAdjustment(PreeditText.AsSpan(), LetterSpacing)))
        {
            if (DrawsEditingVisuals && (PasswordChar == default || RevealPassword))
            {
                displayText = Text ?? string.Empty;
                if (!string.IsNullOrEmpty(PreeditText)) displayText = displayText.Insert(CaretIndex, PreeditText);
            }
            // A previous presentation may have inserted a prefix. Never keep
            // an obsolete clear-text projection after masking is enabled.
            _displayedText = displayText ?? string.Empty;
            return base.CreateTextLayout();
        }
        using var native = base.CreateTextLayout();
        var source = Text ?? string.Empty;
        if (!string.IsNullOrEmpty(PreeditText)) source = source.Insert(CaretIndex, PreeditText);
        var text = source;
        OutputOffsetMapping? outputMap = null;
        IReadOnlyList<TextFieldStyleRange> styles = [];
        IReadOnlyList<TextFieldParagraphRange> paragraphs = [];
        if (outputField is not null)
        {
            (text, outputMap, styles, paragraphs) = outputField.FormatOutput(source,
                new(Math.Clamp(SelectionStart, 0, source.Length), Math.Clamp(SelectionEnd, 0, source.Length)));
            hasLineBreaks = text.IndexOfAny(['\r', '\n']) >= 0;
            projectBreaks = hasLineBreaks && _projectSingleLine;
            limitToFirstLine = hasLineBreaks && outputField.LineLimits.IsSingleLine;
        }
        List<int>? passwordOffsets = null;
        if (projectBreaks)
        {
            text = text.Replace('\r', '\uFEFF').Replace('\n', ' ');
        }
        else if (limitToFirstLine)
        {
            // Avalonia adds an empty line after a final line break even with
            // maxLines=1. Shape only the visible prefix; its indices are unchanged.
            text = text[..text.IndexOfAny(['\r', '\n'])];
        }
        else if (owner is not null)
            (text, passwordOffsets) = owner.ProjectPassword(source, CaretIndex, PreeditText);

        // All editing geometry uses the characters actually shaped, including
        // ligatures between a revealed letter and a mask. Never pass the secret.
        displayText = text;

        int ToDisplay(int index)
        {
            if (outputMap is not null) return Math.Min(text.Length, outputField!.DisplayOffset(outputMap, index));
            if (passwordOffsets is null) return Math.Clamp(index, 0, text.Length);
            var match = passwordOffsets.BinarySearch(Math.Clamp(index, 0, passwordOffsets[^1]));
            return match >= 0 ? match : ~match;
        }
        var typeface = new Typeface(FontFamily, FontStyle, FontWeight, FontStretch);
        ValueSpan<TextRunProperties>? editingOverlay = null;
        if (!string.IsNullOrEmpty(PreeditText) && owner?.UnderlinePreedit != false)
            editingOverlay = new(ToDisplay(CaretIndex), ToDisplay(CaretIndex + PreeditText.Length) - ToDisplay(CaretIndex), new GenericTextRunProperties(typeface,
                FontSize, TextDecorations.Underline, Foreground, fontFeatures: FontFeatures));
        else if (string.IsNullOrEmpty(PreeditText) && ShowSelectionHighlight && SelectionStart != SelectionEnd && SelectionForegroundBrush is { } selection)
            editingOverlay = new(ToDisplay(Math.Min(SelectionStart, SelectionEnd)), Math.Abs(ToDisplay(SelectionStart) - ToDisplay(SelectionEnd)),
                new GenericTextRunProperties(typeface, FontSize, foregroundBrush: selection, fontFeatures: FontFeatures));
        IReadOnlyList<ValueSpan<TextRunProperties>>? overrides = styles.Count > 0
            ? CreateOutputRuns(text.Length, typeface, styles, editingOverlay)
            : editingOverlay is { } overlay ? [overlay] : null;
        var split = styles.Count > 0 ? StyledOutputTextSource.FindCuts(text, overrides!, typeface.Weight) : null;
        var alternate = split.HasValue ? new string(text.AsSpan()) : null;
        var parts = paragraphLayout = paragraphs.Count == 0 || text.Length == 0 ? null : new TextFieldParagraphLayout(text, paragraphs);
        // Only inspect projected glyphs for a password or an output transformation.
        var adjustSpacing = plain || GlyphSpacing.NeedsAdjustment(text.AsSpan(), LetterSpacing);
        var maxWidth = native.MaxWidth;
        var maxHeight = native.MaxHeight;
        TextLayout Layout(IReadOnlyList<ValueSpan<TextRunProperties>>? runs)
        {
            if (split.HasValue || parts is not null || adjustSpacing)
            {
                var defaults = new GenericTextRunProperties(typeface, FontSize, foregroundBrush: Foreground, fontFeatures: FontFeatures);
                var styled = new StyledOutputTextSource(text, alternate ?? text, defaults, runs ?? [], split?.Cuts ?? []);
                using var cache = adjustSpacing ? new TextRunCache() : null;
                if (parts is not null)
                    return parts.Format(this, styled, defaults, maxWidth, maxHeight, limitToFirstLine || _projectSingleLine, cache);
                var paragraph = new GenericTextParagraphProperties(FlowDirection, TextAlignment, true, false,
                    defaults, TextWrapping, LineHeight, 0, LetterSpacing);
                var count = limitToFirstLine ? 1 : 0;
                if (cache is not null) GlyphSpacing.Prepare(cache, styled, paragraph, maxLines: count);
                return new TextLayout(styled, paragraph,
                    maxWidth: maxWidth, maxHeight: maxHeight, maxLines: count, textRunCache: cache);
            }
            return new(text, typeface, FontSize, Foreground, TextAlignment, TextWrapping,
                flowDirection: FlowDirection, maxWidth: maxWidth, maxHeight: maxHeight,
                maxLines: limitToFirstLine ? 1 : 0, lineHeight: LineHeight, letterSpacing: LetterSpacing,
                fontFeatures: FontFeatures, textStyleOverrides: runs);
        }
        var visual = Layout(overrides);
        if (styles.Any(range => range.Style.FontWeight.HasValue) &&
            FallbackWeights.Resolve(visual, text, alternate, typeface, overrides!) is { } corrected)
        {
            visual.Dispose();
            visual = Layout(corrected);
        }
        // Preserve UTF-16 order after projection. Shaped runs may be in visual order.
        _displayedText = text;
        if (outputMap is not null)
        {
            OutputGlyphPaint? paint = null;
            if (styles.Any(range => range.Style.Foreground.HasValue))
            {
                var selection = editingOverlay is { Value.TextDecorations: null } ? editingOverlay : null;
                var colors = selection.HasValue ? CreateOutputRuns(text.Length, typeface, styles, null) : overrides!;
                // The unformatted native line can certify SkParagraph's single-run fast
                // path even if the formatter subsequently creates several foreground runs.
                bool SingleRun(TextLayout layout) => layout.TextLines is [{ TextRuns: [ShapedTextRun run] }] &&
                    run.Text.Span.SequenceEqual(text);
                var uniform = !text.Any(char.IsWhiteSpace) &&
                    styles.All(range => !range.Style.FontWeight.HasValue || range.Style.FontWeight == typeface.Weight);
                var singleShape = uniform && SingleRun(native);
                paint = new OutputGlyphPaint(text, alternate, Foreground, colors, selection, LineHeight, singleShape,
                    uniform && !singleShape && source != text ? MeasureFormattedShape : null);
                bool MeasureFormattedShape()
                {
                    using var plain = Layout(null);
                    return SingleRun(plain);
                }
            }
            OutputTextLine.Install(visual, outputMap, outputField!, source.Length, text.Length, split?.Clusters, paint);
            return visual;
        }
        if (passwordOffsets is null || source.Length == text.Length) return visual;
        sourceOffsets = passwordOffsets;
        using (visual)
            return SecureTextSource.Project(visual, text, passwordOffsets,
                new GenericTextParagraphProperties(FlowDirection, TextAlignment, true, false,
                    new GenericTextRunProperties(typeface, FontSize, foregroundBrush: Foreground, fontFeatures: FontFeatures),
                    TextWrapping, LineHeight, 0, LetterSpacing));
    }
}
