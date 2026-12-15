using Avalonia;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Material3Expressive.Components;

internal readonly record struct FormattedTextOutput(string Text, OutputOffsetMapping Map,
    IReadOnlyList<TextFieldStyleRange> Styles, IReadOnlyList<TextFieldParagraphRange> Paragraphs)
{
    internal bool HasStyles => Styles.Count > 0 || Paragraphs.Count > 0;
}

public partial class StateTextField
{
    public static readonly StyledProperty<Action<TextFieldBuffer>?> OutputTransformationProperty =
        AvaloniaProperty.Register<StateTextField, Action<TextFieldBuffer>?>(nameof(OutputTransformation));

    /// <summary>Formats a copy of the current text for display. <see cref="EditingState"/> retains the original text and selection.</summary>
    /// <remarks>
    /// If the output contains a character or paragraph style, copying and cutting use the source selection
    /// and the automation value exposes the source text. For an unstyled transformation, these
    /// operations use the formatted text. The editor's password protections still apply.
    /// </remarks>
    public Action<TextFieldBuffer>? OutputTransformation
    {
        get => GetValue(OutputTransformationProperty);
        set => SetValue(OutputTransformationProperty, value);
    }

    internal bool HasFormattedOutput => OutputTransformation is not null || !EditingState.Styles.IsEmpty;

    private string? _outputSource;
    private TextFieldStyles _outputStyles;
    private Action<TextFieldBuffer>? _formatter;
    private TextSelection _outputSelection;
    private FormattedTextOutput _output;
    private bool _anchorAtEnd, _cursorAtEnd;
    internal bool TrackingOutputPointer { get; private set; }
    internal string PresentedText => OutputTransformation is null ? Text ?? string.Empty
        : FormatOutput(Text ?? string.Empty, new(SelectionStart, SelectionEnd)).Text;

    internal TextSelection PresentedSelection
    {
        get
        {
            if (OutputTransformation is null) return new(SelectionStart, SelectionEnd);
            var map = FormatOutput(Text ?? string.Empty, new(SelectionStart, SelectionEnd)).Map;
            return new(DisplayOffset(map, SelectionStart), DisplayOffset(map, SelectionEnd));
        }
    }

    internal FormattedTextOutput FormatOutput(string source, TextSelection selection)
    {
        var formatter = OutputTransformation;
        var state = EditingState;
        var styles = state.Styles;
        selection = new(Math.Clamp(selection.Start, 0, source.Length), Math.Clamp(selection.End, 0, source.Length));
        if (_outputSource == source && _outputSelection == selection && _formatter == formatter && _outputStyles == styles)
            return _output;
        // IME preedit and native proposals can reach the presenter before the state changes.
        // Project their spans on a copy, leaving both the draft and output offsets untouched.
        var projected = styles.IsEmpty || source == state.Text ? styles : state.NativeEditBuffer(source, selection).Styles;
        var map = new OutputOffsetMapping();
        var buffer = new TextFieldBuffer(source, selection, map, projected);
        try { formatter?.Invoke(buffer); }
        finally { buffer.FinishOutput(); }
        _output = new(buffer.ToString(), map, buffer.OutputStyles, buffer.ParagraphStyles);
        _outputSource = source;
        _outputStyles = styles;
        _formatter = formatter;
        _outputSelection = selection;
        return _output;
    }

    internal int DisplayOffset(OutputOffsetMapping map, int offset)
    {
        var range = map.FromSource(offset);
        var end = offset == SelectionStart ? _anchorAtEnd : _cursorAtEnd;
        return end ? range.End : range.Start;
    }

    internal void SetPointerAffinity(bool end)
    {
        _cursorAtEnd = end;
    }

    private void RefreshPointerCaret()
    {
        if (OutputTransformation is not null) this.FindDescendantOfType<SecureTextPresenter>()?.RefreshDisplay();
    }

    private void InvalidateOutput()
    {
        _outputSource = null;
        _outputStyles = default;
        _output = default;
        _formatter = null;
        _anchorAtEnd = _cursorAtEnd = false;
        this.FindDescendantOfType<SecureTextPresenter>()?.RefreshDisplay();
    }

    private bool MoveOutputCursor(KeyEventArgs e)
    {
        if (OutputTransformation is null || e.Handled
            || this.FindDescendantOfType<SecureTextPresenter>() is not { } presenter
            || !string.IsNullOrEmpty(presenter.PreeditText)) return false;
        var modifiers = e.KeyModifiers & ~KeyModifiers.Shift;
        var keys = Application.Current?.PlatformSettings?.HotkeyConfiguration;
        var extend = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        bool Matches(List<KeyGesture>? gestures) => gestures?.Any(g => g.Matches(e)) == true;
        var docStart = Matches(extend ? keys?.MoveCursorToTheStartOfDocumentWithSelection : keys?.MoveCursorToTheStartOfDocument);
        var docEnd = Matches(extend ? keys?.MoveCursorToTheEndOfDocumentWithSelection : keys?.MoveCursorToTheEndOfDocument);
        var lineStart = Matches(extend ? keys?.MoveCursorToTheStartOfLineWithSelection : keys?.MoveCursorToTheStartOfLine);
        var lineEnd = Matches(extend ? keys?.MoveCursorToTheEndOfLineWithSelection : keys?.MoveCursorToTheEndOfLine);
        var boundary = docStart || docEnd || lineStart || lineEnd;
        var byWord = modifiers != KeyModifiers.None && modifiers == keys?.WholeWordTextActionModifiers;
        if (!boundary && (e.Key is not (Key.Left or Key.Right or Key.Back or Key.Delete) || modifiers != KeyModifiers.None && !byWord)) return false;
        var deleting = e.Key is Key.Back or Key.Delete;
        if (deleting && (IsReadOnly || extend)) return false;
        var selection = EditingState.Selection;
        var visible = PresentedSelection;
        if (!boundary && !extend && visible.Start != visible.End) return false;
        var forward = deleting ? e.Key == Key.Delete : (e.Key == Key.Right) == (FlowDirection == FlowDirection.LeftToRight);
        var layout = presenter.TextLayout;
        if (layout.TextLines[^1] is not OutputTextLine last) return false;
        (int Offset, bool EndAffinity)? next;
        if (boundary)
        {
            var end = docEnd || lineEnd;
            var offset = end ? Math.Max(visible.Start, visible.End) : Math.Min(visible.Start, visible.End);
            var line = layout.TextLines.Cast<OutputTextLine>().FirstOrDefault(l => offset < l.DisplayLineEnd) ?? last;
            next = line.MoveToBoundary(end, docStart || docEnd, selection.End, _cursorAtEnd);
        }
        else
        {
            var index = layout.GetLineIndexFromCharacterIndex(selection.End, !forward);
            var line = (OutputTextLine)layout.TextLines[index];
            next = line.MoveCursor(selection.End, _cursorAtEnd, forward, deleting, byWord);
        }
        if (next is null) return false;
        var previousAnchor = _anchorAtEnd;
        var previousCursor = _cursorAtEnd;
        _cursorAtEnd = next.Value.EndAffinity;
        var map = _output.Map;
        var span = map.FromSource(next.Value.Offset);
        var visualEnd = _cursorAtEnd ? span.End : span.Start;
        var visualStart = extend || deleting ? visible.Start : visualEnd;
        var anchor = map.FromDisplay(visualStart);
        var cursor = map.FromDisplay(visualEnd);
        var min = Math.Min(anchor.Start, cursor.Start);
        var max = Math.Max(anchor.End, cursor.End);
        var target = visualStart > visualEnd ? new TextSelection(max, min) : new TextSelection(min, max);
        if (!extend || target.Start == target.End) _anchorAtEnd = _cursorAtEnd;
        if (deleting)
        {
            if (min != max) ReplaceAsUser(min, max, string.Empty, true);
        }
        else if (selection != target)
        {
            var buffer = new TextFieldBuffer(EditingState) { Selection = target };
            CommitUserEdit(buffer);
            if (EditingState.Selection == selection)
            {
                _anchorAtEnd = previousAnchor;
                _cursorAtEnd = previousCursor;
            }
        }
        presenter.RefreshDisplay();
        e.Handled = true;
        return true;
    }
}
