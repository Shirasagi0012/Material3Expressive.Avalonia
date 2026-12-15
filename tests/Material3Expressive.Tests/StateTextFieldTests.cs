using Avalonia;
using Avalonia.Controls;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Avalonia.VisualTree;
using Avalonia.Media;
using Material3Expressive.Components;
using Xunit;

namespace Material3Expressive.Tests;

public class StateTextFieldTests
{
    [AvaloniaFact]
    public void HomeAndEndUseDisplayedLineAndDocumentBoundaries()
    {
        var field = new StateTextField { EditingState = new TextFieldState("12\n34", new(1, 1)),
            OutputTransformation = buffer => { buffer.Insert(0, "$"); buffer.Append(" USD"); } };
        var window = DialogTests.Show(field);
        try
        {
            field.Focus();
            Boundary(Key.End);
            Assert.Equal(new TextSelection(3, 3), field.PresentedSelection); // first line
            Boundary(Key.End, RawInputModifiers.Control);
            Assert.Equal(new TextSelection(10, 10), field.PresentedSelection);
            Boundary(Key.Home, RawInputModifiers.Shift);
            Assert.Equal(new TextSelection(10, 4), field.PresentedSelection);
            Assert.Equal(new TextSelection(5, 3), field.EditingState.Selection);
            Boundary(Key.Home, RawInputModifiers.Control);
            Assert.Equal(new TextSelection(0, 0), field.PresentedSelection);
        }
        finally { window.Close(); }

        void Boundary(Key key, RawInputModifiers modifiers = RawInputModifiers.None)
        {
            var physical = key == Key.Home ? PhysicalKey.Home : PhysicalKey.End;
            window.KeyPress(key, modifiers, physical, null);
            window.KeyRelease(key, modifiers, physical, null);
        }
    }

    [AvaloniaFact]
    public void InsertedNewlineHasTwoVisibleCaretPositionsAtOneSourceOffset()
    {
        var field = new StateTextField { EditingState = new TextFieldState("ab", new(0, 0)),
            OutputTransformation = b => b.Insert(1, "\n") };
        var window = DialogTests.Show(field);
        try
        {
            field.Focus();
            var presenter = field.FindDescendantOfType<SecureTextPresenter>()!;
            Right();
            var before = presenter.CursorRectangle;
            Assert.Equal(new TextSelection(1, 1), field.PresentedSelection);
            Right();
            var after = presenter.CursorRectangle;
            Assert.Equal(new TextSelection(2, 2), field.PresentedSelection);
            Assert.True(after.Y > before.Y && after.X < before.X, $"{before} -> {after}");
        }
        finally { window.Close(); }
        void Right()
        {
            window.KeyPress(Key.Right, RawInputModifiers.None, PhysicalKey.ArrowRight, null);
            window.KeyRelease(Key.Right, RawInputModifiers.None, PhysicalKey.ArrowRight, null);
        }
    }

    [AvaloniaFact]
    public void OutputTextWrapsAndMapsRangesAcrossLinesAndEmptyDrafts()
    {
        var state = new TextFieldState("a😀b\nxyz", new(7, 1));
        var field = new StateTextField { EditingState = state, Width = 95, OutputTransformation = b =>
        {
            b.Insert(0, "[");
            if (b.Length >= 4) b.Replace(2, 4, "顔");
            b.Append("]");
        }};
        var window = DialogTests.Show(field);
        try
        {
            field.Focus();
            var p = field.FindDescendantOfType<SecureTextPresenter>()!;
            Assert.Equal("[a顔b\nxyz]", p.DisplayedText);
            Assert.Equal(new TextSelection(7, 2), field.PresentedSelection);
            var boxes = p.TextLayout.HitTestTextRange(1, 6).ToArray();
            Assert.True(boxes.Length >= 2);
            Assert.True(boxes[^1].Y > boxes[0].Y);
            var request = new TextInputMethodClientRequestedEventArgs { RoutedEvent = InputElement.TextInputMethodClientRequestedEvent };
            field.RaiseEvent(request);
            Assert.Equal(state.Text, request.Client!.SurroundingText);
            Assert.Equal(state.Selection, request.Client.Selection);
            Assert.Equal("[a顔b\nxyz]", ControlAutomationPeer.CreatePeerForElement(field)!.GetProvider<IValueProvider>()!.Value);
            state.ClearText();
            Assert.Equal("[]", p.DisplayedText);
            Assert.Equal(new TextSelection(0, 0), state.Selection);
            Assert.True(p.TextLayout.Width > 0);
            field.OutputTransformation = b => { b.Insert(0, "**"); b.RevertAllChanges(); };
            Assert.Equal("", p.DisplayedText);
            state.SetTextAndSelectAll("abc");
            Assert.Equal("abc", p.DisplayedText);
            Assert.Equal(new TextSelection(0, 3), field.PresentedSelection);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task OutputFormattingPreservesTheRawDraftAndSkipsInsideInsertedText()
    {
        var state = new TextFieldState("123456", new(2, 2));
        var field = new SearchBarInputField { EditingState = state, OutputTransformation = b =>
        {
            if (b.Length > 3) b.Insert(3, " -- ");
            b.SelectAll();
        }};
        var window = DialogTests.Show(field);
        try
        {
            field.Focus();
            var presenter = field.FindDescendantOfType<SecureTextPresenter>()!;
            Assert.Equal(("123456", "123 -- 456"), (field.Text, presenter.DisplayedText));
            Arrow(Key.Right);
            Assert.Equal(new TextSelection(3, 3), field.PresentedSelection);
            var left = presenter.CursorRectangle;
            Arrow(Key.Right);
            Assert.Equal(new TextSelection(7, 7), field.PresentedSelection);
            var right = presenter.CursorRectangle;
            Assert.True(right.X > left.X + 8);
            Assert.Equal(new TextSelection(3, 3), state.Selection);
            Arrow(Key.Right);
            Arrow(Key.Left, true);
            Assert.Equal(new TextSelection(4, 3), state.Selection);
            Assert.Equal(new TextSelection(8, 7), field.PresentedSelection);
            window.KeyTextInput("X");
            Assert.Equal("123X56", state.Text);
            field.Undo();
            Assert.Equal("123456", state.Text);
            state.Edit(b => b.Selection = new(5, 1));
            field.Copy();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("23 -- 45", await window.Clipboard!.TryGetTextAsync());
            foreach (var (x, expected) in new[] { (left.X + 1, 3), (right.X - 1, 7) })
            {
                var point = presenter.TranslatePoint(new(x, left.Center.Y), window)!.Value;
                window.MouseDown(point, MouseButton.Left);
                window.MouseUp(point, MouseButton.Left);
                Assert.Equal(new TextSelection(3, 3), state.Selection);
                Assert.Equal(new TextSelection(expected, expected), field.PresentedSelection);
            }
            Arrow(Key.Back);
            Assert.Equal("123456", state.Text);
            Assert.Equal(new TextSelection(3, 3), field.PresentedSelection);
            Arrow(Key.Back);
            Assert.Equal("12456", state.Text);
            field.OutputTransformation = b => b.Replace(0, b.Length, "****");
            state.Edit(b => b.Selection = new(0, 0));
            Arrow(Key.Right);
            Assert.Equal(new TextSelection(5, 5), state.Selection);
            field.OutputTransformation = null;
            Assert.Equal("12456", field.Text);
        }
        finally { window.Close(); }
        void Arrow(Key key, bool shift = false)
        {
            var modifiers = shift ? RawInputModifiers.Shift : RawInputModifiers.None;
            var physical = key switch { Key.Left => PhysicalKey.ArrowLeft, Key.Right => PhysicalKey.ArrowRight, _ => PhysicalKey.Backspace };
            window.KeyPress(key, modifiers, physical, null);
            window.KeyRelease(key, modifiers, physical, null);
        }
    }

    [AvaloniaFact]
    public void SecureInputClientDoesNotExposeStateOrAcceptSelectionWrites()
    {
        var state = new TextFieldState("protected", new(4, 1));
        var field = new StateTextField { EditingState = state };
        MaterialSecureTextField.SetIsSecure(field, true);
        var window = DialogTests.Show(field);
        try
        {
            field.Focus();
            var request = new TextInputMethodClientRequestedEventArgs { RoutedEvent = InputElement.TextInputMethodClientRequestedEvent };
            field.RaiseEvent(request);
            var client = Assert.IsAssignableFrom<TextInputMethodClient>(request.Client);
            Assert.False(client.SupportsSurroundingText);
            Assert.Empty(client.SurroundingText);
            Assert.Equal(default, client.Selection);
            var before = state.Selection;
            client.Selection = new(7, 5);
            Assert.Equal(before, state.Selection);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ImeSelectionAndSelectAllUseOneUserEdit()
    {
        var state = new TextFieldState("abcdef", new(1, 2));
        var field = new StateTextField { EditingState = state };
        var window = DialogTests.Show(field);
        try
        {
            field.Focus();
            var request = new TextInputMethodClientRequestedEventArgs { RoutedEvent = InputElement.TextInputMethodClientRequestedEvent };
            field.RaiseEvent(request);
            var client = Assert.IsAssignableFrom<TextInputMethodClient>(request.Client);
            var proposals = new List<TextSelection>();
            var published = new List<TextSelection>();
            var clientSelections = new List<TextSelection>();
            client.SelectionChanged += (_, _) => clientSelections.Add(client.Selection);
            state.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(state.Selection)) published.Add(state.Selection); };
            field.InputTransformation = new(buffer =>
            {
                proposals.Add(buffer.Selection);
                if (buffer.Selection == new TextSelection(0, 6)) buffer.RevertAllChanges();
            });
            client.Selection = new(5, 3);
            client.ExecuteContextMenuAction(ContextMenuAction.SelectAll);
            Assert.Equal([new(5, 3), new(0, 6)], proposals);
            Assert.Equal([new TextSelection(5, 3)], published);
            Assert.Equal(published, clientSelections);
            Assert.Equal(new TextSelection(5, 3), client.Selection);
            Assert.False(state.UndoState.CanUndo);
            field.IsReadOnly = true;
            client.Selection = new(0, 0);
            Assert.Equal(new TextSelection(5, 3), state.Selection);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void LineLimitsPreserveRawTextAndSwitchBetweenSearchSubmissionAndLineBreak()
    {
        using var clock = new MotionTestClockScope();
        Assert.Throws<ArgumentOutOfRangeException>(() => TextFieldLineLimits.MultiLine(0, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => TextFieldLineLimits.MultiLine(4, 3));
        Assert.True(new StateTextField().AcceptsReturn);
        var search = new SearchBarInputField { State = new SearchBarState() };
        var submissions = 0;
        search.SearchRequested += (_, _) => submissions++;
        var window = DialogTests.Show(search);
        try
        {
            search.Focus();
            Assert.False(search.AcceptsReturn);
            window.KeyTextInput("a\r\nb\nc");
            Assert.Equal("a\r\nb\nc", search.EditingState.Text);
            Assert.Equal(new TextSelection(6, 6), search.EditingState.Selection);
            var presenter = search.FindDescendantOfType<SecureTextPresenter>()!;
            Assert.Equal("a\uFEFF b c", presenter.DisplayedText);
            search.EditingState.Edit(edit => edit.Selection = new(4, 1));
            search.LineLimits = TextFieldLineLimits.MultiLine(2, 3);
            Assert.Equal(new TextSelection(4, 1), search.EditingState.Selection);
            Assert.Equal((2, 3, TextWrapping.Wrap), (search.MinLines, search.MaxLines, search.TextWrapping));
            Assert.Equal("a\uFEFF b c", presenter.DisplayedText);
            search.EditingState = new TextFieldState(search.EditingState.Text, search.EditingState.Selection);
            Assert.True(presenter.TextLayout.TextLines.Count > 1);
            search.EditingState.SetTextAndPlaceCursorAtEnd("q");
            Enter();
            Assert.Equal(("q\n", 0), (search.EditingState.Text, submissions));
            search.LineLimits = TextFieldLineLimits.SingleLine;
            Assert.Single(presenter.TextLayout.TextLines);
            Enter();
            Assert.Equal(("q\n", 1), (search.EditingState.Text, submissions));
            Assert.Equal((1, 1, TextWrapping.NoWrap), (search.MinLines, search.MaxLines, search.TextWrapping));
        }
        finally { window.Close(); }
        void Enter()
        {
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        }
    }

    [Fact]
    public void EditIsAtomicAndCallbackFailureOrNestedEditLeavesOriginalValue()
    {
        var state = new TextFieldState("abcdef", new(5, 2));
        List<(string Text, TextSelection Selection)> seen = [];
        state.PropertyChanged += (_, _) => seen.Add((state.Text, state.Selection));
        state.Edit(edit =>
        {
            edit.Replace(3, 4, "XYZ");
            Assert.Equal(new TextSelection(2, 7), edit.Selection);
            edit.Delete(-10, 1);
            edit.Insert(900, "!");
            Assert.Equal("abcdef", edit.OriginalText);
            Assert.Equal(new TextSelection(5, 2), edit.OriginalSelection);
        });
        Assert.Equal("bcXYZef!", state.Text);
        Assert.Equal(new TextSelection(1, 6), state.Selection);
        Assert.All(seen, value => Assert.Equal((state.Text, state.Selection), value));
        Assert.Throws<InvalidOperationException>(() => state.Edit(e => { e.Delete(0, e.Length); state.ClearText(); }));
        Assert.Throws<ArgumentOutOfRangeException>(() => state.Edit(e => e.Selection = new(0, 500)));
        Assert.Equal("bcXYZef!", state.Text);
        state.Edit(e => { e.Delete(2, 5); e.RevertAllChanges(); });
        Assert.Equal(2, seen.Count);
        state.SetTextAndSelectAll("😀");
        Assert.Equal(new TextSelection(0, 2), state.Selection);
        state.ClearText();
        Assert.Equal(new TextSelection(0, 0), state.Selection);
    }

    [Fact]
    public void ChangeRangesMapToOriginalTextAndMergeAdjacentReplacementsInEitherDirection()
    {
        var state = new TextFieldState("abcdefghij");
        state.Edit(buffer =>
        {
            buffer.Replace(1, 3, "X");
            buffer.Delete(6, 8);
            Assert.Equal(new TextFieldChange(new(1, 2), new(1, 3)), buffer.Changes[0]);
            Assert.Equal(new TextFieldChange(new(6, 6), new(7, 9)), buffer.Changes[1]);
            buffer.Insert(0, "!");
            Assert.Equal(new TextFieldChange(new(7, 7), new(7, 9)), buffer.Changes[2]);
            buffer.Replace(3, 7, "..");
            Assert.Equal(2, buffer.Changes.Count);
            Assert.Equal(new TextFieldChange(new(2, 5), new(1, 9)), buffer.Changes[1]);
            List<int> visited = [];
            buffer.Changes.ForEachChangeReversed(c =>
            {
                visited.Add(c.Range.Start);
                buffer.Insert(c.Range.End, "x");
            });
            Assert.Equal([2, 0], visited);
            buffer.RevertAllChanges();
            Assert.Empty(buffer.Changes);
            buffer.Replace(2, 2, "");
            Assert.Empty(buffer.Changes);
        });
        Assert.Equal("abcdefghij", state.Text);
    }

    [Fact]
    public void UndoHistoryLimitsCommittedOperationsAndKeepsCompoundEditsAtomic()
    {
        var state = new TextFieldState("0");
        for (var i = 1; i <= 105; i++) state.SetTextAndPlaceCursorAtEnd(i.ToString());
        for (var i = 0; i < 100; i++) state.UndoState.Undo();
        Assert.False(state.UndoState.CanUndo);
        Assert.Equal("5", state.Text);
        state.Edit(b => { b.Insert(0, "["); b.Append("]"); b.SelectAll(); });
        Assert.False(state.UndoState.CanRedo);
        state.UndoState.Undo();
        Assert.Equal("5", state.Text);
        state.UndoState.Redo();
        Assert.Equal(("[5]", new TextSelection(0, 3)), (state.Text, state.Selection));
    }

    [Fact]
    public void SavedHistoryRestoresBothBranchesThroughJsonAndRejectsDamagedEdits()
    {
        var state = new TextFieldState("abc", new(3, 1));
        state.SetTextAndPlaceCursorAtEnd("one");
        state.SetTextAndSelectAll("two");
        state.UndoState.Undo();
        var snapshot = state.Save();
        var json = System.Text.Json.JsonSerializer.Serialize(snapshot);
        var restored = TextFieldState.Restore(System.Text.Json.JsonSerializer.Deserialize<TextFieldStateSnapshot>(json)!);
        restored.UndoState.Redo();
        Assert.Equal(("two", new TextSelection(0, 3)), (restored.Text, restored.Selection));
        restored.UndoState.Undo();
        restored.UndoState.Undo();
        Assert.Equal(("abc", new TextSelection(3, 1)), (restored.Text, restored.Selection));
        Assert.Equal("one", state.Text);
        state.SetTextAndSelectAll("branch");
        var branched = TextFieldState.Restore(state.Save());
        Assert.False(branched.UndoState.CanRedo);
        branched.UndoState.Undo();
        Assert.Equal("one", branched.Text);
        branched.UndoState.Redo();
        Assert.Equal("branch", branched.Text);
        Assert.Throws<ArgumentException>(() => TextFieldState.Restore(snapshot with { Text = "damaged" }));
    }

    [AvaloniaFact]
    public void SharedHistoryGroupsByTimeAndDirectionAndRestoresTheSelectionInBothEditors()
    {
        using var clock = new MotionTestClockScope();
        var time = new ComposeAnimation.TestSupport.ManualTimeProvider();
        var state = new TextFieldState("", null, time);
        var editor = new StateTextField { EditingState = state };
        var other = new StateTextField { EditingState = state };
        var window = DialogTests.Show(new StackPanel { Children = { editor, other } });
        try
        {
            editor.Focus();
            window.KeyTextInput("a");
            time.AdvanceBy(TimeSpan.FromMilliseconds(4999));
            window.KeyTextInput("b");
            time.AdvanceBy(TimeSpan.FromMilliseconds(1));
            window.KeyTextInput("c");
            Assert.True(other.CanUndo);
            window.KeyPress(Key.Z, RawInputModifiers.Control, PhysicalKey.Z, "z");
            window.KeyRelease(Key.Z, RawInputModifiers.Control, PhysicalKey.Z, "z");
            Assert.Equal("ab", editor.Text);
            other.Undo();
            Assert.Equal("", state.Text);
            Assert.False(editor.CanUndo);
            editor.Redo();
            Assert.Equal(new TextSelection(2, 2), state.Selection);
            state.SetTextAndSelectAll("four");
            Assert.False(editor.CanRedo);
            state.Edit(b => b.Selection = new(3, 1));
            window.KeyTextInput("!");
            other.Undo();
            Assert.Equal("four", state.Text);
            Assert.Equal((3, 1), (other.SelectionStart, other.SelectionEnd));
            state.UndoState.ClearHistory();
            Assert.False(editor.CanUndo);
            Assert.False(other.CanRedo);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void SearchFieldsShareTheQueryAndSelectionIndependentlyOfTheExpandedPresentation()
    {
        using var clock = new MotionTestClockScope();
        var search = new SearchBarState();
        var query = new TextFieldState("Kyoto", new(3, 1));
        var anchor = new SearchBarInputField { State = search, EditingState = query };
        var popup = new SearchBarInputField { State = search, EditingState = query, InputTransformation = TextFieldInputTransformation.MaxLength(5) };
        var window = DialogTests.Show(new StackPanel { Children = { anchor, popup } });
        try
        {
            popup.Focus();
            window.KeyTextInput("i");
            Assert.Equal("Kito", anchor.Text);
            Assert.Equal(new TextSelection(2, 2), query.Selection);
            var submitted = "";
            popup.SearchRequested += (_, _) => submitted = popup.EditingState.Text;
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            Assert.Equal("Kito", submitted);
            var peer = ControlAutomationPeer.CreatePeerForElement(popup)!;
            Assert.False(string.IsNullOrEmpty(peer.GetName()));
            peer.GetProvider<IValueProvider>()!.SetValue("unaccepted");
            Assert.Equal("Kito", query.Text);
            var replacement = new TextFieldState("Work", new(4, 1));
            popup.EditingState = replacement;
            query.ClearText();
            Assert.Equal("Work", popup.Text);
            Assert.Same(search, popup.State);
            Assert.Equal((4, 1), (popup.SelectionStart, popup.SelectionEnd));
        }
        finally { window.Close(); }
    }

    [Fact]
    public void LengthFiltersValidateTheirLimitAndKeepTheOriginalRejectContract()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => TextFieldInputTransformation.MaxLengthTrim(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => TextFieldInputTransformation.MaxLengthReject(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => TextFieldInputTransformation.MaxLength(-1));

        foreach (var filter in new[] { TextFieldInputTransformation.MaxLengthReject(4), TextFieldInputTransformation.MaxLength(4) })
        {
            var buffer = new TextFieldBuffer("abcd", new(3, 1));
            buffer.Replace(1, 3, "123");
            buffer.Selection = new(4, 4);
            filter.TransformInput(buffer);
            Assert.Equal("abcd", buffer.ToString());
            Assert.Equal(new TextSelection(3, 1), buffer.Selection);
            Assert.Empty(buffer.Changes);

            buffer.Replace(1, 3, "12");
            filter.TransformInput(buffer);
            Assert.Equal("a12d", buffer.ToString());
        }
    }

    [Fact]
    public void MaxLengthTrimRemovesExcessFromTheRightmostChangedRangesFirst()
    {
        var buffer = new TextFieldBuffer("abcd", new(4, 4));
        buffer.Insert(3, "567");
        buffer.Insert(1, "1234");
        TextFieldInputTransformation.MaxLengthTrim(7).TransformInput(buffer);
        Assert.Equal("a123bcd", buffer.ToString());
        Assert.Equal(new TextSelection(7, 7), buffer.Selection);
        Assert.Equal(new TextSelection(1, 4), buffer.Changes[0].Range);
        Assert.Equal(new TextSelection(6, 6), buffer.Changes[1].Range);

        var combined = new TextFieldBuffer("", default);
        combined.Insert(0, "1234567890");
        combined.Delete(0, 7);
        combined.Insert(3, "123");
        TextFieldInputTransformation.MaxLengthTrim(5).TransformInput(combined);
        Assert.Equal("89012", combined.ToString());
        Assert.Equal(new TextSelection(5, 5), combined.Selection);
    }

    [Theory]
    [InlineData("ac", 1, "12345", 3, "a1c", 2)]
    [InlineData("abc", 3, "12345", 5, "abc12", 5)]
    [InlineData("abcdef", 3, "g", 5, "abcde", 3)]
    [InlineData("", 0, "abc", 0, "", 0)]
    [InlineData("", 0, "😀xy", 3, "😀x", 3)]
    public void MaxLengthTrimRetainsUnchangedTextAndUpdatesTheCaret(
        string original, int cursor, string insertion, int limit, string expected, int expectedCursor)
    {
        var buffer = new TextFieldBuffer(original, new(cursor, cursor));
        buffer.Insert(cursor, insertion);
        TextFieldInputTransformation.MaxLengthTrim(limit).TransformInput(buffer);
        Assert.Equal(expected, buffer.ToString());
        Assert.Equal(new TextSelection(expectedCursor, expectedCursor), buffer.Selection);
    }

    [AvaloniaFact]
    public async Task MaxLengthTrimPreservesTheSuffixAndUndoRestoresDirectedSelection()
    {
        var state = new TextFieldState("draft", new(4, 1));
        var field = new StateTextField { EditingState = state, InputTransformation = TextFieldInputTransformation.MaxLengthTrim(4) };
        var window = DialogTests.Show(field);
        try
        {
            field.Focus();
            await window.Clipboard!.SetTextAsync("12345");
            field.Paste();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(("d12t", new TextSelection(3, 3)), (state.Text, state.Selection));
            field.Undo();
            Assert.Equal(("draft", new TextSelection(4, 1)), (state.Text, state.Selection));
            field.Redo();
            Assert.Equal(("d12t", new TextSelection(3, 3)), (state.Text, state.Selection));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task FiltersChangeOnlyUserTransactionsAndRejectWithoutTruncatingOrLosingSelection()
    {
        using var clock = new MotionTestClockScope();
        var calls = 0;
        var state = new TextFieldState("abc", new(3, 1));
        var transform = new TextFieldInputTransformation(b =>
        {
            calls++;
            if (b.ToString().Contains('!')) b.RevertAllChanges();
        }).Then(TextFieldInputTransformation.MaxLength(4))
          .Then(TextFieldInputTransformation.ByValue((_, proposed) => proposed.Replace("xy", "XY")));
        var field = new StateTextField { EditingState = state, InputTransformation = transform };
        var window = DialogTests.Show(field);
        try
        {
            field.Focus();
            field.RaiseEvent(new TextInputEventArgs { RoutedEvent = InputElement.TextInputEvent, Text = "too long" });
            Assert.Equal(("abc", new TextSelection(3, 1)), (state.Text, state.Selection));
            window.KeyTextInput("xy");
            Assert.Equal("aXY", state.Text);
            field.Undo();
            Assert.Equal("abc", state.Text);
            field.Redo();
            Assert.Equal("aXY", state.Text);
            state.SetTextAndSelectAll("five!");
            Assert.Equal(2, calls);
            await window.Clipboard!.SetTextAsync("xy");
            field.Paste();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("XY", field.Text);
            Assert.Equal(state.Text, field.Text);
            field.SelectAll();
            field.Cut();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("", state.Text);
            Assert.Equal("XY", await window.Clipboard!.TryGetTextAsync());
            var peer = ControlAutomationPeer.CreatePeerForElement(field)!.GetProvider<IValueProvider>()!;
            peer.SetValue("12345");
            Assert.Equal("", state.Text);
            peer.SetValue("1234");
            Assert.Equal("1234", state.Text);
            field.InputTransformation = new(b => { if (b.Length < b.OriginalText.Length) b.RevertAllChanges(); });
            window.KeyPress(Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null);
            window.KeyRelease(Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null);
            Assert.Equal("1234", state.Text);
            Assert.Equal(new TextSelection(4, 4), state.Selection);
            field.InputTransformation = null;
            window.KeyTextInput("!");
            Assert.Equal("1234!", state.Text);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void SharedStateAcceptsNativeTextSelectionDeletionAndReplacement()
    {
        using var clock = new MotionTestClockScope();
        var state = new TextFieldState("abc", new(2, 1));
        var first = new StateTextField { EditingState = state };
        var second = new StateTextField { EditingState = state };
        var window = DialogTests.Show(new StackPanel { Children = { first, second } });
        try
        {
            first.Focus();
            first.RaiseEvent(new TextInputEventArgs { RoutedEvent = InputElement.TextInputEvent, Text = "XY" });
            Assert.Equal("aXYc", state.Text);
            Assert.Equal(3, state.Selection.End);
            Assert.Equal((first.Text, first.SelectionEnd), (second.Text, second.SelectionEnd));
            window.KeyPress(Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null);
            window.KeyRelease(Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null);
            Assert.Equal("aXc", state.Text);
            Assert.Equal(new TextSelection(2, 2), state.Selection);
            second.IsReadOnly = true;
            state.SetTextAndSelectAll("new");
            Assert.Equal("new", second.SelectedText);
            var replacement = new TextFieldState("paper", new(80, -1));
            second.EditingState = replacement;
            Assert.Equal((5, 0), (second.SelectionStart, second.SelectionEnd));
            state.ClearText();
            Assert.Equal("paper", second.Text);
            second.IsReadOnly = false;
            second.CaretIndex = 1;
            Assert.Equal(new TextSelection(1, 1), replacement.Selection);
        }
        finally { window.Close(); }
    }
}
