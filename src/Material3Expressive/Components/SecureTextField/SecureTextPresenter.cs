using Avalonia.Controls.Presenters;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.TextFormatting;
using Avalonia.Utilities;
using System.Runtime.InteropServices;
using System.Text;

namespace Material3Expressive.Components;

// The shared template uses native layout unless secure or single-line projection is needed.
internal sealed class SecureTextPresenter : TextPresenter
{
    protected override Type StyleKeyOverride => typeof(TextPresenter);
    internal void RefreshDisplay() => InvalidateTextLayout();
    internal string DisplayedText { get { _ = TextLayout; return _displayedText; } }
    private string _displayedText = string.Empty;
    private TextFieldState? _projectionState;
    private Action<TextFieldBuffer>? _projectionOutput;
    private bool _projectSingleLine;

    protected override void OnPropertyChanged(Avalonia.AvaloniaPropertyChangedEventArgs change)
    {
        if (change.Property == PreeditTextProperty && TemplatedParent is SecureTextField owner)
            owner.PreeditChanged(PreeditText);
        base.OnPropertyChanged(change);
    }

    protected override void OnDetachedFromVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        _projectionState = null;
        RefreshDisplay();
        base.OnDetachedFromVisualTree(e);
    }

    protected override TextLayout CreateTextLayout()
    {
        var owner = TemplatedParent as SecureTextField;
        var outputField = TemplatedParent as StateTextField;
        if (outputField?.OutputTransformation is null || PasswordChar != default && !RevealPassword) outputField = null;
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
        if (owner is null && outputField is null && !projectBreaks && !limitToFirstLine) return base.CreateTextLayout();
        using var native = base.CreateTextLayout();
        var source = Text ?? string.Empty;
        if (!string.IsNullOrEmpty(PreeditText)) source = source.Insert(CaretIndex, PreeditText);
        var text = source;
        OutputOffsetMapping? outputMap = null;
        IReadOnlyList<TextFieldStyleRange> styles = [];
        if (outputField is not null)
        {
            (text, outputMap, styles) = outputField.FormatOutput(source,
                new(Math.Clamp(SelectionStart, 0, source.Length), Math.Clamp(SelectionEnd, 0, source.Length)));
            hasLineBreaks = text.IndexOfAny(['\r', '\n']) >= 0;
            projectBreaks = hasLineBreaks && _projectSingleLine;
            limitToFirstLine = hasLineBreaks && outputField.LineLimits.IsSingleLine;
        }
        var offsets = new List<int> { 0 };
        if (projectBreaks)
        {
            text = text.Replace('\r', '\uFEFF').Replace('\n', ' ');
            offsets.AddRange(Enumerable.Range(1, source.Length));
        }
        else if (limitToFirstLine)
        {
            // Avalonia adds an empty line after a final line break even with
            // maxLines=1. Shape only the visible prefix; its indices are unchanged.
            text = text[..text.IndexOfAny(['\r', '\n'])];
            offsets.AddRange(Enumerable.Range(1, text.Length));
        }
        else if (owner is not null && owner.TextObfuscationMode != TextObfuscationMode.Visible)
        {
            var display = new StringBuilder();
            var sourceIndex = 0;
            var codepointIndex = 0;
            var preeditLength = PreeditText?.Length ?? 0;
            var preeditCodepoints = PreeditText?.EnumerateRunes().Count() ?? 0;
            foreach (var rune in source.EnumerateRunes())
            {
                var inPreedit = preeditLength != 0 && sourceIndex >= CaretIndex && sourceIndex < CaretIndex + preeditLength;
                var committedIndex = codepointIndex - (preeditLength != 0 && sourceIndex >= CaretIndex + preeditLength
                    ? preeditCodepoints : 0);
                // A preedit reveal is confined to the composition. Its UTF-16 insertion
                // point must never expose a committed character after a surrogate pair.
                if (owner.TextObfuscationMode is TextObfuscationMode.RevealLastTyped or TextObfuscationMode.System
                    && (owner.RevealingPreedit
                        ? inPreedit && sourceIndex == owner.RevealIndex
                        : !inPreedit && committedIndex == owner.RevealIndex))
                {
                    display.Append(rune.ToString());
                    for (var index = 1; index <= rune.Utf16SequenceLength; index++) offsets.Add(sourceIndex + index);
                }
                else
                {
                    display.Append(owner.PasswordChar);
                    offsets.Add(sourceIndex + rune.Utf16SequenceLength);
                }
                sourceIndex += rune.Utf16SequenceLength;
                codepointIndex++;
            }
            text = display.ToString();
        }
        else offsets.AddRange(Enumerable.Range(1, source.Length));
        int ToDisplay(int index)
        {
            if (outputMap is not null) return Math.Min(text.Length, outputField!.DisplayOffset(outputMap, index));
            var match = offsets.BinarySearch(Math.Clamp(index, 0, offsets[^1]));
            return match >= 0 ? match : ~match;
        }
        var typeface = new Typeface(FontFamily, FontStyle, FontWeight, FontStretch);
        ValueSpan<TextRunProperties>? editingOverlay = null;
        if (!string.IsNullOrEmpty(PreeditText) && owner?.TextObfuscationMode != TextObfuscationMode.RevealLastTyped)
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
        var maxWidth = native.MaxWidth;
        var maxHeight = native.MaxHeight;
        TextLayout Layout(IReadOnlyList<ValueSpan<TextRunProperties>>? runs)
        {
            if (split is { } boundary)
            {
                var defaults = new GenericTextRunProperties(typeface, FontSize, foregroundBrush: Foreground, fontFeatures: FontFeatures);
                var paragraph = new GenericTextParagraphProperties(FlowDirection, TextAlignment, true, false,
                    defaults, TextWrapping, LineHeight, 0, LetterSpacing);
                return new TextLayout(new StyledOutputTextSource(text, alternate!, defaults, runs!, boundary.Cuts), paragraph,
                    maxWidth: maxWidth, maxHeight: maxHeight, maxLines: limitToFirstLine ? 1 : 0);
            }
            return new(text, typeface, FontSize, Foreground, TextAlignment, TextWrapping,
                flowDirection: FlowDirection, maxWidth: maxWidth, maxHeight: maxHeight,
                maxLines: limitToFirstLine ? 1 : 0, lineHeight: LineHeight, letterSpacing: LetterSpacing,
                fontFeatures: FontFeatures, textStyleOverrides: runs);
        }
        var visual = Layout(overrides);
        if (styles.Any(range => range.Style.FontWeight.HasValue) &&
            ResolveFallbackWeights(visual, text, alternate, typeface, overrides!) is { } corrected)
        {
            visual.Dispose();
            visual = Layout(corrected);
        }
        if (outputMap is not null)
        {
            _displayedText = text;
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
        if (source.Length == text.Length || limitToFirstLine)
        {
            // The formatter adds a synthetic space only to obtain empty-line metrics.
            _displayedText = text.Length == 0 ? string.Empty
                : string.Concat(visual.TextLines.SelectMany(line => line.TextRuns).Select(run => run.Text.ToString()));
            return visual;
        }
        using (visual)
            return SecureTextSource.Project(visual, text, offsets,
                new GenericTextParagraphProperties(FlowDirection, TextAlignment, true, false,
                    new GenericTextRunProperties(typeface, FontSize, foregroundBrush: Foreground, fontFeatures: FontFeatures),
                    TextWrapping, LineHeight, 0, LetterSpacing), out _displayedText);
    }

    // Avalonia 12.1.5 TextCharacters first tries the preceding run's fallback face, even
    // across a weight change. Keep the shaper's script, cluster boundaries and family;
    // only repeat layout if that family can supply the requested weight.
    private static IReadOnlyList<ValueSpan<TextRunProperties>>? ResolveFallbackWeights(TextLayout layout,
        string text, string? alternate, Typeface typeface, IReadOnlyList<ValueSpan<TextRunProperties>> overrides)
    {
        List<ValueSpan<TextRunProperties>>? fallbacks = null;
        foreach (var line in layout.TextLines)
        foreach (var run in line.TextRuns)
        {
            if (run.Properties is not { } properties || properties.Typeface.FontFamily.Equals(typeface.FontFamily) ||
                !MemoryMarshal.TryGetString(run.Text, out var source, out var start, out var length) ||
                !(ReferenceEquals(source, text) || ReferenceEquals(source, alternate)) || length == 0) continue;
            (fallbacks ??= []).Add(new(start, length, properties));
        }
        if (fallbacks is null) return null;
        // Bidi lines expose their runs in visual order. Match the source spans in logical order.
        fallbacks.Sort((left, right) => left.Start.CompareTo(right.Start));
        var needsCorrection = false;
        var index = 0;
        for (var i = 0; i < fallbacks.Count; i++)
        {
            var fallback = fallbacks[i];
            while (index < overrides.Count && overrides[index].Start + overrides[index].Length <= fallback.Start) index++;
            var expected = index < overrides.Count && overrides[index].Start <= fallback.Start
                ? overrides[index].Value.Typeface : typeface;
            var props = fallback.Value;
            if (props.Typeface.Weight == expected.Weight) continue;
            var face = new Typeface(props.Typeface.FontFamily, expected.Style, expected.Weight, expected.Stretch);
            if (!FontManager.Current.TryGetGlyphTypeface(face, out var glyphs) ||
                ReferenceEquals(glyphs, props.Typeface.GlyphTypeface)) continue;
            fallbacks[i] = new(fallback.Start, fallback.Length, new GenericTextRunProperties(face,
                props.FontRenderingEmSize, props.TextDecorations, props.ForegroundBrush, props.BackgroundBrush,
                props.BaselineAlignment, props.CultureInfo, props.FontFeatures));
            needsCorrection = true;
        }
        if (!needsCorrection) return null;

        // Pin adjacent fallback runs too: an unstyled letter following bold would otherwise
        // inherit the just-corrected bold face for the same reason. Preserve original overrides
        // outside these runs, including text which the initial line wrapping did not display.
        var corrected = new List<ValueSpan<TextRunProperties>>();
        index = 0;
        var position = 0;
        foreach (var fallback in fallbacks)
        {
            CopyOriginalBefore(fallback.Start);
            corrected.Add(fallback);
            position = fallback.Start + fallback.Length;
        }
        CopyOriginalBefore(text.Length);
        return corrected;

        void CopyOriginalBefore(int limit)
        {
            while (index < overrides.Count && overrides[index].Start < limit)
            {
                var original = overrides[index];
                var start = Math.Max(position, original.Start);
                var end = original.Start + original.Length;
                if (start < Math.Min(end, limit))
                    corrected.Add(new(start, Math.Min(end, limit) - start, original.Value));
                if (end > limit) break;
                index++;
            }
        }
    }

    // TextLayout takes ordered, disjoint runs of complete properties. Compose span styles
    // can overlap and inherit individual properties from every earlier style still in range.
    private IReadOnlyList<ValueSpan<TextRunProperties>> CreateOutputRuns(int length, Typeface typeface,
        IReadOnlyList<TextFieldStyleRange> styles, ValueSpan<TextRunProperties>? editingOverlay)
    {
        const int overlayIndex = -1;
        var boundaries = new List<(int Offset, int Index, bool Starts)>();
        for (var i = 0; i < styles.Count; i++)
        {
            var range = styles[i];
            AddRange(i, range.Start, range.End);
        }
        if (editingOverlay is { } overlay) AddRange(overlayIndex, overlay.Start, overlay.Start + overlay.Length);
        boundaries.Sort((left, right) => left.Offset.CompareTo(right.Offset));

        var colors = new SortedSet<int>();
        var weights = new SortedSet<int>();
        var runs = new List<ValueSpan<TextRunProperties>>();
        var inOverlay = false;
        var previous = 0;
        foreach (var (offset, index, starts) in boundaries)
        {
            if (previous < offset && (inOverlay || colors.Count > 0 || weights.Count > 0))
            {
                var layer = inOverlay ? editingOverlay!.Value.Value : null;
                var face = weights.Count == 0 ? typeface
                    : new Typeface(FontFamily, FontStyle, styles[weights.Max].Style.FontWeight!.Value, FontStretch);
                // Selection may supply its own foreground; IME underlining composes with output color.
                var brush = layer is { TextDecorations: null } ? layer.ForegroundBrush
                    : colors.Count == 0 ? Foreground : new ImmutableSolidColorBrush(styles[colors.Max].Style.Foreground!.Value);
                runs.Add(new(previous, offset - previous, new GenericTextRunProperties(face, FontSize,
                    layer?.TextDecorations, brush, fontFeatures: FontFeatures)));
            }
            if (index == overlayIndex) inOverlay = starts;
            else
            {
                var style = styles[index].Style;
                if (style.Foreground.HasValue) SetActive(colors, index, starts);
                if (style.FontWeight.HasValue) SetActive(weights, index, starts);
            }
            previous = offset;
        }
        return runs;

        void AddRange(int index, int start, int end)
        {
            end = Math.Min(length, end); // A single-line layout can clip the formatted text.
            if (start >= end) return;
            boundaries.Add((start, index, true));
            boundaries.Add((end, index, false));
        }

        static void SetActive(SortedSet<int> active, int index, bool starts)
        {
            if (starts) active.Add(index);
            else active.Remove(index);
        }
    }
}
