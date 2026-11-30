using Avalonia.Controls.Presenters;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Utilities;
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
        if (outputField is not null)
        {
            (text, outputMap) = outputField.FormatOutput(source,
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
        IReadOnlyList<ValueSpan<TextRunProperties>>? overrides = null;
        if (!string.IsNullOrEmpty(PreeditText) && owner?.TextObfuscationMode != TextObfuscationMode.RevealLastTyped)
            overrides = [new(ToDisplay(CaretIndex), ToDisplay(CaretIndex + PreeditText.Length) - ToDisplay(CaretIndex), new GenericTextRunProperties(typeface,
                FontSize, TextDecorations.Underline, Foreground, fontFeatures: FontFeatures))];
        else if (string.IsNullOrEmpty(PreeditText) && ShowSelectionHighlight && SelectionStart != SelectionEnd && SelectionForegroundBrush is { } selection)
            overrides = [new(ToDisplay(Math.Min(SelectionStart, SelectionEnd)), Math.Abs(ToDisplay(SelectionStart) - ToDisplay(SelectionEnd)),
                new GenericTextRunProperties(typeface, FontSize, foregroundBrush: selection, fontFeatures: FontFeatures))];
        var visual = new TextLayout(text, typeface, FontSize, Foreground, TextAlignment, TextWrapping,
            flowDirection: FlowDirection, maxWidth: native.MaxWidth, maxHeight: native.MaxHeight,
            maxLines: limitToFirstLine ? 1 : 0, lineHeight: LineHeight, letterSpacing: LetterSpacing,
            fontFeatures: FontFeatures, textStyleOverrides: overrides);
        if (outputMap is not null)
        {
            _displayedText = text;
            OutputTextLine.Install(visual, outputMap, outputField!, source.Length, text.Length);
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
}
