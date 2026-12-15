using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Input.Raw;
using Avalonia.Input.TextInput;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ComposeAnimation;
using ComposeAnimation.TestSupport;
using Material3Expressive.Components;
using Material3Expressive.Styles;
using Xunit;

namespace Material3Expressive.Tests;

public sealed class SecureTextObfuscationTests
{
    [AvaloniaFact]
    public void ExternalPasswordStateCommitsOnlyFilteredEditsAndRestoresDirectedSelection()
    {
        using var scene = new Scene(TextObfuscationMode.RevealLastTyped);
        var state = new TextFieldState("1224", new(3, 1));
        var field = scene.Field;
        field.EditingState = state;
        field.InputTransformation = PinFilter();
        Assert.Equal((3, 1), (field.SelectionStart, field.SelectionEnd));
        Assert.Equal("••••", scene.Display);
        var published = new List<(string, TextSelection)>();
        state.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(state.Text)) published.Add((state.Text, state.Selection));
        };
        scene.Type("x");
        Assert.Empty(published);
        Assert.False(state.UndoState.CanUndo);
        scene.Type("7");
        Assert.Equal([("174", new TextSelection(2, 2))], published);
        Assert.Equal("•7•", scene.Display);
        Assert.True(field.CanUndo);
        Assert.False(((TextBox)field).CanUndo);
        field.Undo();
        Assert.Equal("1224", state.Text);
        Assert.Equal((3, 1), (field.SelectionStart, field.SelectionEnd));
        Assert.True(field.CanRedo);
        field.Redo();
        Assert.Equal("174", field.Text);
        state.Edit(b => b.Selection = new(3, 2));
        Assert.Equal((3, 2), (field.SelectionStart, field.SelectionEnd));
        field.SelectionStart = 0;
        Assert.Equal(new TextSelection(0, 2), state.Selection);
        state.SetTextAndPlaceCursorAtEnd("external");
        Assert.Equal("external", field.Text);
        Assert.Equal(string.Empty, Assert.IsAssignableFrom<IValueProvider>(ControlAutomationPeer.CreatePeerForElement(field)).Value);
    }

    [AvaloniaFact]
    public void ExternalPasswordSwapDropsRevealCompositionAndPriorHistoryEvenForEqualText()
    {
        using var scene = new Scene(TextObfuscationMode.RevealLastTyped, outlined: true);
        var field = scene.Field;
        field.UndoLimit = 7;
        scene.Type("1");
        scene.Type("2");
        var first = new TextFieldState("12");
        field.EditingState = first;
        Assert.Equal("••", scene.Display);
        Assert.False(field.CanUndo);
        ((TextBox)field).Undo();
        Assert.Equal("12", field.Text);
        scene.Type("3");
        var request = new TextInputMethodClientRequestedEventArgs { RoutedEvent = InputElement.TextInputMethodClientRequestedEvent };
        field.RaiseEvent(request);
        var oldClient = request.Client!;
        oldClient.SetPreeditText("4");
        Assert.Equal("•••4", scene.Display);
        var next = new TextFieldState("123");
        field.EditingState = next;
        oldClient.SetPreeditText("5");
        oldClient.ExecuteContextMenuAction(ContextMenuAction.SelectAll);
        Assert.Equal("•••", scene.Display);
        Assert.Equal(new TextSelection(3, 3), next.Selection);
        first.ClearText();
        Assert.Equal("123", field.Text);
        Assert.False(field.CanUndo);
        field.EditingState = null;
        Assert.Empty(field.Text!);
        Assert.Equal(7, field.UndoLimit);
        field.Undo();
        Assert.Empty(field.Text!);
        Assert.Equal("123", next.Text);
        scene.Type("6");
        field.Undo();
        Assert.True(string.IsNullOrEmpty(field.Text));
    }

    [AvaloniaFact]
    public void ExternalPasswordStateUsesOneHistoryForKeyboardAndAutomation()
    {
        using var scene = new Scene();
        var state = new TextFieldState();
        var field = scene.Field;
        field.EditingState = state;
        scene.Type("1");
        scene.Type("2");
        scene.Window.KeyPress(Key.Z, RawInputModifiers.Control, PhysicalKey.Z, "z");
        scene.Window.KeyRelease(Key.Z, RawInputModifiers.Control, PhysicalKey.Z, "z");
        Assert.Empty(state.Text);
        Assert.True(field.CanRedo);
        state.UndoState.Redo();
        Assert.Equal("12", field.Text);
        var peer = Assert.IsAssignableFrom<IValueProvider>(ControlAutomationPeer.CreatePeerForElement(field));
        peer.SetValue("34");
        Assert.Equal("34", state.Text);
        state.UndoState.Undo();
        Assert.Equal("12", field.Text);
        field.IsUndoEnabled = false;
        scene.Type("3");
        Assert.Equal("123", state.Text);
        Assert.False(state.UndoState.CanUndo);
        Assert.False(state.UndoState.CanRedo);
    }

    [AvaloniaFact]
    public void ExternalPasswordStateCannotReceiveAnEditFromThePreviousFilter()
    {
        using var scene = new Scene();
        var field = scene.Field;
        var first = new TextFieldState("1");
        var next = new TextFieldState("2");
        field.EditingState = first;
        field.InputTransformation = new(_ => field.EditingState = next);
        scene.Type("3");
        Assert.Equal("2", field.Text);
        Assert.Equal("1", first.Text);
        Assert.Equal("2", next.Text);
        Assert.Equal("•", scene.Display);
    }

    [AvaloniaFact]
    public async Task ExternalPasswordSwapDiscardsClipboardDataRequestedByTheOldState()
    {
        using var scene = new Scene();
        var field = scene.Field;
        var first = new TextFieldState("1");
        var next = new TextFieldState("2");
        field.EditingState = first;
        var data = new DataTransfer();
        var read = false;
        data.Add(DataTransferItem.Create(DataFormat.Text, () =>
        {
            read = true;
            field.EditingState = next;
            return "3";
        }));
        var clipboard = scene.Window.Clipboard!;
        await clipboard.SetDataAsync(data);
        try
        {
            Assert.False(read);
            field.Paste();
            Dispatcher.UIThread.RunJobs();
            Assert.True(read);
            Assert.Same(next, field.EditingState);
            Assert.Equal("2", field.Text);
            Assert.Equal("1", first.Text);
            Assert.False(next.UndoState.CanUndo);
        }
        finally { await clipboard.ClearAsync(); }
    }

    [AvaloniaFact]
    public void SecureKeyboardAcceptsPinAndRefreshesOptionsWithoutRelaxingRestrictions()
    {
        using var scene = new Scene();
        var field = scene.Field;
        var request = new TextInputMethodClientRequestedEventArgs { RoutedEvent = InputElement.TextInputMethodClientRequestedEvent };
        field.RaiseEvent(request);
        var resets = 0;
        request.Client!.ResetRequested += (_, _) => resets++;
        Assert.Equal(TextInputContentType.Password, TextInputOptions.GetContentType(field));
        TextInputOptions.SetContentType(field, TextInputContentType.Pin);
        TextInputOptions.SetLocaleHints(field, ["zh-CN"]);
        TextInputOptions.SetReturnKeyType(field, TextInputReturnKeyType.Send);
        Assert.Equal(3, resets);
        TextInputOptions.SetIsSensitive(field, false);
        TextInputOptions.SetShowSuggestions(field, true);
        TextInputOptions.SetAutoCapitalization(field, true);
        var options = TextInputOptions.FromStyledElement(field);
        Assert.Equal(TextInputContentType.Pin, options.ContentType);
        Assert.Equal(["zh-CN"], options.LocaleHints);
        Assert.Equal(TextInputReturnKeyType.Send, options.ReturnKeyType);
        Assert.True(options.IsSensitive);
        Assert.False(options.ShowSuggestions);
        Assert.False(options.AutoCapitalization);
        Assert.False(options.Multiline);
        Assert.False(request.Client.SupportsSurroundingText);
        TextInputOptions.SetContentType(field, TextInputContentType.Normal);
        Assert.Equal(TextInputContentType.Password, TextInputOptions.GetContentType(field));
    }

    [AvaloniaFact]
    public void SecureKeyboardDefersTheClientUntilRequestedAndRestartsOnFocusChange()
    {
        using var scene = new Scene();
        var field = scene.Field;
        TextInputMethodClient? Query()
        {
            var request = new TextInputMethodClientRequestedEventArgs { RoutedEvent = InputElement.TextInputMethodClientRequestedEvent };
            field.RaiseEvent(request);
            return request.Client;
        }
        field.ShowKeyboardOnFocus = false;
        Assert.Null(Query());
        scene.Type("1");
        Assert.Equal("1", field.Text);
        field.RequestKeyboard();
        Assert.False(Query()!.SupportsSurroundingText);
        scene.Other.Focus();
        field.Focus();
        Assert.Null(Query());
        var point = field.TranslatePoint(new Rect(field.Bounds.Size).Center, scene.Window)!.Value;
        scene.Window.MouseDown(point, MouseButton.Left);
        scene.Window.MouseUp(point, MouseButton.Left);
        Assert.False(Query()!.SupportsSurroundingText);
        var calls = 0;
        MaterialTextField.SetKeyboardActionHandler(field, (_, args) =>
        {
            Assert.Equal(TextInputReturnKeyType.Go, args.Action);
            ++calls;
        });
        Assert.True(MaterialTextField.PerformKeyboardAction(field, TextInputReturnKeyType.Go));
        field.IsReadOnly = true;
        Assert.False(MaterialTextField.PerformKeyboardAction(field, TextInputReturnKeyType.Go));
        Assert.Equal(1, calls);
    }

    [AvaloniaFact]
    public void SecureLayoutReportsOnlyProjectedRunsAndStopsAfterUnsubscribe()
    {
        using var scene = new Scene(outlined: true);
        var field = scene.Field;
        field.TextObfuscationMode = TextObfuscationMode.Hidden;
        var count = 0;
        var projected = string.Empty;
        void Layout(object? sender, MaterialTextLayoutEventArgs args)
        {
            Assert.Same(field, sender);
            Assert.Equal(1, args.LineCount);
            Assert.True(args.Size.Width > 0 && args.FirstBaseline > 0);
            ++count;
            projected = string.Concat(args.Layout.TextLines.SelectMany(line => line.TextRuns).Select(run => run.Text.ToString()));
            if (projected == "••••")
            {
                Assert.Equal(4, args.TextLength);
                Assert.Empty(args.GetRangeBounds(2, 3));
                Assert.Single(args.GetRangeBounds(2, 4));
                Assert.Equal(args.GetBoundingBox(2), args.GetBoundingBox(3));
                Assert.Equal(1, args.GetWordBoundary(0).End);
            }
        }
        field.TextLayoutChanged += Layout;
        scene.Type("ab");
        Assert.Equal("••", projected);
        scene.Type("😀");
        Assert.Equal("••••", projected); // two source offsets, one masked glyph
        var observed = count;
        scene.Window.UpdateLayout();
        Assert.Equal(observed, count);
        field.TextLayoutChanged -= Layout;
        scene.Type("c");
        Assert.Equal(observed, count);
    }

    private static TextFieldInputTransformation PinFilter() =>
        TextFieldInputTransformation.MaxLength(6).Then(new(buffer =>
        {
            if (!buffer.ToString().All(char.IsAsciiDigit)) buffer.RevertAllChanges();
        }));

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DefaultSystemModeMasksTypingAndCompositionImmediatelyOnDesktop(bool outlined)
    {
        using var scene = new Scene(outlined: outlined);
        Assert.Equal(TextObfuscationMode.System, scene.Field.TextObfuscationMode);
        scene.Type("a");
        Assert.Equal("•", scene.Display);
        var request = new TextInputMethodClientRequestedEventArgs { RoutedEvent = InputElement.TextInputMethodClientRequestedEvent };
        scene.Field.RaiseEvent(request);
        request.Client!.SetPreeditText("b", 1);
        Assert.Equal("••", scene.Display);
        var presenter = scene.Field.GetVisualDescendants().OfType<SecureTextPresenter>().Single();
        Assert.All(presenter.TextLayout.TextLines.Single().TextRuns.OfType<ShapedTextRun>(), run =>
            Assert.False(run.Properties.TextDecorations?.Any(d => d.Location == TextDecorationLocation.Underline) == true));
        request.Client.SetPreeditText(null);
        scene.Type("b");
        Assert.Equal("ab", scene.Field.Text);
        Assert.Equal("••", scene.Display);
        Assert.Equal(0, scene.Time.ActiveTimerCount);
    }

    [AvaloniaFact]
    public async Task PinValidatesKeyboardClipboardAndAutomationBeforePublishingOrRevealing()
    {
        using var scene = new Scene(TextObfuscationMode.RevealLastTyped);
        var field = scene.Field;
        field.InputTransformation = PinFilter();
        var published = new List<string?>();
        field.PropertyChanged += (_, e) => { if (e.Property == TextBox.TextProperty) published.Add(field.Text); };
        scene.Type("1"); Assert.Equal("1", scene.Display);
        scene.Type("x"); Assert.Equal("•", scene.Display);
        await scene.Window.Clipboard!.SetTextAsync("2x");
        field.Paste(); Dispatcher.UIThread.RunJobs();
        Assert.Equal("1", field.Text);
        await scene.Window.Clipboard!.SetTextAsync("23456");
        field.Paste(); Dispatcher.UIThread.RunJobs();
        Assert.Equal("••••••", scene.Display);
        scene.Type("7"); Assert.Equal("123456", field.Text);
        field.Undo(); Assert.Equal("1", field.Text);
        field.Redo(); Assert.Equal("123456", field.Text);
        var peer = Assert.IsAssignableFrom<IValueProvider>(ControlAutomationPeer.CreatePeerForElement(field));
        field.SelectionStart = 4; field.SelectionEnd = 2;
        peer.SetValue("12x"); Assert.Equal("123456", field.Text);
        Assert.Equal((4, 2), (field.SelectionStart, field.SelectionEnd));
        peer.SetValue("9"); Assert.Equal("9", scene.Display);
        Assert.Equal(string.Empty, peer.Value);
        peer.SetValue(""); Assert.Equal("", field.Text);
        Assert.All(published, value => Assert.True(value is not null && value.Length <= 6 && value.All(char.IsAsciiDigit)));
        field.Text = "external"; Assert.Equal("external", field.Text);
    }

    [AvaloniaFact]
    public void MaxLengthTrimFiltersCompositionBeforeDecidingWhichCharacterToReveal()
    {
        using var scene = new Scene(TextObfuscationMode.RevealLastTyped);
        scene.Field.Text = "ac";
        scene.Field.CaretIndex = 1;
        scene.Field.InputTransformation = TextFieldInputTransformation.MaxLengthTrim(3);
        var request = new TextInputMethodClientRequestedEventArgs { RoutedEvent = InputElement.TextInputMethodClientRequestedEvent };
        scene.Field.RaiseEvent(request);
        request.Client!.SetPreeditText("bxy", 3);
        Assert.Equal("abc", scene.Field.Text);
        Assert.Equal(2, scene.Field.CaretIndex);
        Assert.Equal("•b•", scene.Display);
        scene.Advance(1500);
        Assert.Equal("•••", scene.Display);
    }

    [AvaloniaFact]
    public void PinChecksPreeditBeforeDisplayAndChecksTheCommittedInputAgain()
    {
        using var scene = new Scene(TextObfuscationMode.RevealLastTyped);
        scene.Field.InputTransformation = PinFilter();
        var request = new TextInputMethodClientRequestedEventArgs { RoutedEvent = InputElement.TextInputMethodClientRequestedEvent };
        scene.Field.RaiseEvent(request);
        var client = request.Client!;
        client.SetPreeditText("x", 1); Assert.Equal("", scene.Display);
        client.SetPreeditText("1", 1); Assert.Equal("1", scene.Display);
        Assert.True(string.IsNullOrEmpty(scene.Field.Text));
        scene.Field.InputTransformation = new(b => b.RevertAllChanges());
        client.SetPreeditText("1", 1); Assert.Equal("•", scene.Display);
        scene.Field.InputTransformation = PinFilter();
        client.SetPreeditText(null); scene.Type("1"); Assert.Equal("1", scene.Field.Text);
        client.SetPreeditText("x", 1); Assert.Equal("•", scene.Display);
        Assert.Equal(string.Empty, client.SurroundingText);
        scene.Field.InputTransformation = new(b => b.SetTextIfChanged(b.ToString().Replace("２", "2")));
        client.SetPreeditText("２", 1); Assert.Equal("12", scene.Field.Text);
        Assert.Equal("•2", scene.Display);
    }

    [AvaloniaFact]
    public void FilterReceivesExactRepeatedDeletionAndCanVetoSelectionAndDeletion()
    {
        using var scene = new Scene();
        var field = scene.Field;
        field.Text = "111"; field.CaretIndex = 2;
        TextSelection? removed = null;
        var calls = 0;
        field.InputTransformation = new(buffer =>
        {
            calls++;
            if (buffer.Changes.Count != 0) removed = buffer.Changes[0].OriginalRange;
            buffer.RevertAllChanges();
        });
        scene.Window.KeyPress(Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null);
        scene.Window.KeyRelease(Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null);
        Assert.Equal(new TextSelection(1, 2), removed);
        field.CoerceValue(TextBox.TextProperty);
        Assert.Equal("111", field.Text); Assert.Equal(2, field.CaretIndex);
        scene.Window.KeyPress(Key.Left, RawInputModifiers.Shift, PhysicalKey.ArrowLeft, null);
        scene.Window.KeyRelease(Key.Left, RawInputModifiers.Shift, PhysicalKey.ArrowLeft, null);
        Assert.Equal((2, 2), (field.SelectionStart, field.SelectionEnd));
        Assert.Equal(2, calls);
        field.InputTransformation = PinFilter();
        scene.Window.KeyPress(Key.Delete, RawInputModifiers.None, PhysicalKey.Delete, null);
        Assert.Equal("11", field.Text);
    }

    [AvaloniaFact]
    public void AcceptingFilterPreservesNativeTypingUndoGroups()
    {
        static (string?, string?) Edit(bool filter)
        {
            using var scene = new Scene();
            if (filter) scene.Field.InputTransformation = PinFilter();
            foreach (var digit in "1234") scene.Type(digit.ToString());
            scene.Field.Undo();
            var undone = scene.Field.Text;
            scene.Field.Redo();
            return (undone, scene.Field.Text);
        }
        Assert.Equal(Edit(false), Edit(true));
    }

    [AvaloniaFact]
    public void PinRejectsWithoutChangingRedoAndPublishesOnlyAcceptedRewrites()
    {
        using var scene = new Scene();
        var field = scene.Field;
        var mirror = new TextBox();
        field.Bind(TextBox.TextProperty, new Avalonia.Data.Binding(nameof(TextBox.Text))
        {
            Source = mirror, Mode = Avalonia.Data.BindingMode.TwoWay
        });
        var published = new List<string?>();
        mirror.PropertyChanged += (_, e) => { if (e.Property == TextBox.TextProperty) published.Add(mirror.Text); };
        field.InputTransformation = new TextFieldInputTransformation(b => b.SetTextIfChanged(b.ToString().Replace("２", "2")))
            .Then(PinFilter());
        scene.Type("1"); scene.Type("２"); Assert.Equal("12", mirror.Text);
        field.Undo(); Assert.Equal("1", mirror.Text);
        scene.Type("x"); Assert.True(field.CanRedo);
        field.Redo(); Assert.Equal("12", mirror.Text);
        field.Undo(); scene.Type("3"); Assert.False(field.CanRedo);
        Assert.Equal("13", mirror.Text);
        Assert.All(published, value => Assert.True(value!.All(char.IsAsciiDigit)));
    }

    [AvaloniaFact]
    public void FilterCanKeepDirectedSelectionForMouseAndImeMenuActions()
    {
        using var scene = new Scene();
        var field = scene.Field;
        field.Text = "1234"; field.SelectionStart = 3; field.SelectionEnd = 1;
        field.InputTransformation = new(b => b.RevertAllChanges());
        var request = new TextInputMethodClientRequestedEventArgs { RoutedEvent = InputElement.TextInputMethodClientRequestedEvent };
        field.RaiseEvent(request);
        request.Client!.ExecuteContextMenuAction(ContextMenuAction.SelectAll);
        Assert.Equal((3, 1), (field.SelectionStart, field.SelectionEnd));
        scene.Window.UpdateLayout();
        var presenter = field.GetVisualDescendants().OfType<SecureTextPresenter>().Single();
        var point = presenter.TranslatePoint(new Point(1, presenter.Bounds.Height / 2), scene.Window)!.Value;
        scene.Window.MouseDown(point, MouseButton.Left);
        scene.Window.MouseUp(point, MouseButton.Left);
        Assert.Equal((3, 1), (field.SelectionStart, field.SelectionEnd));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void LastTypedUsesExactDeadlineAndNewIndexRestartsIt(bool outlined)
    {
        using var scene = new Scene(TextObfuscationMode.RevealLastTyped, outlined);
        scene.Type("a"); Assert.Equal("a", scene.Display);
        scene.Advance(1000); scene.Type("b"); Assert.Equal("•b", scene.Display);
        scene.Advance(1499); Assert.Equal("•b", scene.Display);
        scene.Advance(1); Assert.Equal("••", scene.Display);
        Assert.Equal("ab", scene.Field.Text);
    }

    [AvaloniaTheory]
    [InlineData(Key.Left, RawInputModifiers.None)]
    [InlineData(Key.Left, RawInputModifiers.Shift)]
    [InlineData(Key.A, RawInputModifiers.Control)]
    public void UserSelectionHidesTheTypedUnitEvenWithoutAnApplicationFilter(Key key, RawInputModifiers modifiers)
    {
        using var scene = new Scene(TextObfuscationMode.RevealLastTyped);
        scene.Field.EditingState = new TextFieldState("AB");
        scene.Type("i");
        Assert.Equal("••i", scene.Display);
        scene.Window.KeyPress(key, modifiers, PhysicalKey.None, null);
        scene.Window.KeyRelease(key, modifiers, PhysicalKey.None, null);
        Assert.NotEqual(new TextSelection(3, 3), scene.Field.EditingState.Selection);
        Assert.Equal("•••", scene.Display);
        Assert.Equal("ABi", scene.Field.Text);
        scene.Advance(1500);
        Assert.Equal("•••", scene.Display);
    }

    [AvaloniaFact]
    public void SelectionByPointerHidesTheTypedUnitButProgrammaticSelectionKeepsItsDeadline()
    {
        using var scene = new Scene(TextObfuscationMode.RevealLastTyped);
        var state = new TextFieldState("AB");
        scene.Field.EditingState = state;
        scene.Type("i");
        state.Edit(b => b.Selection = new(0, 1));
        Assert.Equal("••i", scene.Display);
        var presenter = scene.Field.FindDescendantOfType<SecureTextPresenter>()!;
        var point = presenter.TranslatePoint(new Point(1, presenter.Bounds.Center.Y), scene.Window)!.Value;
        scene.Window.MouseDown(point, MouseButton.Left);
        scene.Window.MouseUp(point, MouseButton.Left);
        Assert.Equal(new TextSelection(0, 0), state.Selection);
        Assert.Equal("•••", scene.Display);
    }

    [AvaloniaFact]
    public void ReplacementAtSameIndexKeepsDeadlineWhileSelectionAloneKeepsReveal()
    {
        using var scene = new Scene(TextObfuscationMode.RevealLastTyped);
        scene.Type("a"); scene.Advance(1000); scene.Field.SelectAll();
        Assert.Equal("a", scene.Display);
        scene.Type("b"); Assert.Equal("b", scene.Display);
        scene.Advance(499); Assert.Equal("b", scene.Display);
        scene.Advance(1); Assert.Equal("•", scene.Display);
        scene.Field.SelectAll(); scene.Type("b"); Assert.Equal("b", scene.Display);
        scene.Advance(1500); Assert.Equal("•", scene.Display);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void CommittedInputAfterASurrogate_OnlyShowsTheInsertedUnit(bool filtered)
    {
        using var scene = new Scene(TextObfuscationMode.RevealLastTyped);
        var field = scene.Field;
        if (filtered) field.InputTransformation = TextFieldInputTransformation.MaxLength(12);
        field.Text = "😀ab";
        field.CaretIndex = 2;
        scene.Type("x");
        Assert.Equal("😀xab", field.Text);
        Assert.Equal("•x••", scene.Display);
        var presenter = field.GetVisualDescendants().OfType<SecureTextPresenter>().Single();
        Assert.Equal("••x••", string.Concat(presenter.TextLayout.TextLines.SelectMany(line => line.TextRuns)
            .Select(run => run.Text.ToString())));
        scene.Advance(1500);
        Assert.Equal("••••", scene.Display);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ProgramReplacement_CannotBorrowAUserReveal(bool useState)
    {
        using var scene = new Scene(TextObfuscationMode.RevealLastTyped);
        var field = scene.Field;
        if (useState) field.EditingState = new TextFieldState();
        scene.Type("x");
        Assert.Equal("x", scene.Display);
        if (field.EditingState is { } state) state.SetTextAndPlaceCursorAtEnd("new");
        else field.Text = "new";
        Assert.Equal("•••", scene.Display);
        var presenter = field.GetVisualDescendants().OfType<SecureTextPresenter>().Single();
        Assert.All(presenter.TextLayout.TextLines.SelectMany(line => line.TextRuns),
            run => Assert.All(run.Text.ToString(), ch => Assert.Equal('•', ch)));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReentrantEditingStateChange_DoesNotAuthorizeDisplayOfTheReplacement(bool filtered)
    {
        using var scene = new Scene();
        var field = scene.Field;
        field.EditingState = new TextFieldState();
        if (filtered) field.InputTransformation = TextFieldInputTransformation.MaxLength(6);
        var next = new TextFieldState("yz", new(2, 0));
        field.TextChanging += (_, _) =>
        {
            if (field.Text == "x") field.EditingState = next;
        };
        scene.Type("x");
        Assert.Same(next, field.EditingState);
        Assert.Equal("yz", field.Text);
        Assert.Equal("••", scene.Display);
        Assert.Equal(new TextSelection(2, 0), new(field.SelectionStart, field.SelectionEnd));
        Assert.Equal(new TextSelection(2, 0), next.Selection);
        Assert.False(next.UndoState.CanUndo);
    }

    [AvaloniaFact]
    public void NativeUndoOfAReplacement_CannotRevealThePreviousCharacter()
    {
        using var scene = new Scene(TextObfuscationMode.RevealLastTyped);
        var field = scene.Field;
        field.Text = "a";
        field.SelectAll();
        scene.Type("b");
        Assert.Equal("b", scene.Display);
        scene.Window.KeyPress(Key.Z, RawInputModifiers.Control, PhysicalKey.None, null);
        scene.Window.KeyRelease(Key.Z, RawInputModifiers.Control, PhysicalKey.None, null);
        Assert.Equal("a", field.Text);
        Assert.Equal("•", scene.Display);
    }

    [AvaloniaFact]
    public void ClearingStateInsideTextChanging_PreventsNativeUndoIntoTheOldAccount()
    {
        using var scene = new Scene();
        var field = scene.Field;
        field.EditingState = new TextFieldState("a");
        field.TextChanging += (_, _) =>
        {
            if (field.Text == "ab") field.EditingState = null;
        };
        scene.Type("b");
        Assert.Null(field.EditingState);
        Assert.Empty(field.Text!);
        field.Undo();
        Assert.Empty(field.Text!);
        Assert.Empty(scene.Display);
    }

    [AvaloniaFact]
    public void UserEditsAndProgramWritesHaveDistinctRevealSemantics()
    {
        using var scene = new Scene(TextObfuscationMode.RevealLastTyped);
        scene.Type("ab"); Assert.Equal("••", scene.Display);
        scene.Type("c"); Assert.Equal("••c", scene.Display);
        scene.Field.Text = "xyz"; Assert.Equal("•••", scene.Display);
        scene.Field.CaretIndex = 3;
        scene.Window.KeyPress(Key.Back, RawInputModifiers.None, PhysicalKey.None, null);
        scene.Window.KeyRelease(Key.Back, RawInputModifiers.None, PhysicalKey.None, null);
        Assert.Equal("••", scene.Display);
    }

    [AvaloniaTheory]
    [InlineData(TextObfuscationMode.Hidden, "••")]
    [InlineData(TextObfuscationMode.System, "••")]
    [InlineData(TextObfuscationMode.Visible, "ab")]
    [InlineData(TextObfuscationMode.RevealLastTyped, "•b")]
    public void ModesAreIndependentFromNativeRevealPassword(TextObfuscationMode mode, string display)
    {
        using var scene = new Scene(mode);
        scene.Field.RevealPassword = true;
        scene.Type("a"); scene.Type("b"); Assert.Equal(display, scene.Display);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EndingTheScopeWhileFocused_HidesImmediatelyAndAllowsTheNextEdit(bool preedit)
    {
        using var scene = new Scene(TextObfuscationMode.RevealLastTyped);
        var field = scene.Field;
        TextInputMethodClient? client = null;
        if (preedit)
        {
            var request = new TextInputMethodClientRequestedEventArgs { RoutedEvent = InputElement.TextInputMethodClientRequestedEvent };
            field.RaiseEvent(request);
            client = request.Client!;
            client.SetPreeditText("a");
        }
        else scene.Type("a");
        Assert.Equal("a", scene.Display);
        var scope = AnimationScope.Get(field);
        var ending = scope.Diagnostics.EndAsync();
        var atEnd = scene.Display;
        await ending;
        Assert.Equal("•", atEnd);
        Assert.Equal("•", scene.Display);
        Assert.True(field.IsFocused);
        client?.SetPreeditText(null);
        scene.Type("b");
        Assert.NotSame(scope, AnimationScope.Get(field));
        var prefix = preedit ? "" : "•";
        scene.Advance(1499);
        Assert.Equal(prefix + "b", scene.Display);
        scene.Advance(1);
        Assert.Equal(prefix + "•", scene.Display);
    }

    [AvaloniaFact]
    public void FocusLossModeChangesAndDetachCancelReveal()
    {
        using var scene = new Scene(TextObfuscationMode.RevealLastTyped);
        scene.Type("a"); scene.Other.Focus(); Assert.Equal("•", scene.Display);
        scene.Field.Focus(); scene.Type("b"); Assert.Equal("•b", scene.Display);
        scene.Field.TextObfuscationMode = TextObfuscationMode.Hidden; Assert.Equal("••", scene.Display);
        scene.Field.TextObfuscationMode = TextObfuscationMode.RevealLastTyped; Assert.Equal("••", scene.Display);
        scene.Type("c"); scene.Panel.Children.Remove(scene.Field);
        Dispatcher.UIThread.RunJobs(); Assert.Equal(0, scene.Time.ActiveTimerCount);
        scene.Panel.Children.Add(scene.Field); scene.Window.UpdateLayout(); Assert.Equal("•••", scene.Display);
    }

    [AvaloniaFact]
    public async Task SingleCharacterPasteUsesSameInputRuleAndNeverExports()
    {
        using var scene = new Scene(TextObfuscationMode.RevealLastTyped);
        await scene.Window.Clipboard!.SetTextAsync("x"); scene.Field.Paste(); Dispatcher.UIThread.RunJobs();
        Assert.Equal("x", scene.Display);
        await scene.Window.Clipboard!.SetTextAsync("yz\nignored"); scene.Field.Paste(); Dispatcher.UIThread.RunJobs();
        Assert.Equal("•••", scene.Display); Assert.Equal("xyz", scene.Field.Text);
        scene.Field.Undo(); Assert.Equal("x", scene.Field.Text);
        scene.Field.Redo(); Assert.Equal("xyz", scene.Field.Text);
        scene.Field.TextObfuscationMode = TextObfuscationMode.Visible;
        scene.Field.SelectAll(); await scene.Window.Clipboard!.SetTextAsync("sentinel");
        scene.Field.Copy(); scene.Field.Cut();
        Assert.Equal("sentinel", await scene.Window.Clipboard!.TryGetTextAsync());
        Assert.Equal("xyz", scene.Field.Text);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PasteRemainsCancelableByControlAndAncestorHandlers(bool ancestor)
    {
        using var scene = new Scene(TextObfuscationMode.RevealLastTyped);
        scene.Type("a");
        await scene.Window.Clipboard!.SetTextAsync("b");
        var invoked = false;
        (ancestor ? (InputElement)scene.Panel : scene.Field).AddHandler(TextBox.PastingFromClipboardEvent, (_, e) =>
        {
            invoked = true;
            e.Handled = true;
        });
        scene.Field.Paste(); Dispatcher.UIThread.RunJobs();
        Assert.True(invoked);
        Assert.Equal("a", scene.Field.Text);
        Assert.Equal("a", scene.Display);
        scene.Advance(1500); Assert.Equal("•", scene.Display);
    }

    [AvaloniaFact]
    public void AutomationAndImeNeverExportEvenInVisibleMode()
    {
        using var scene = new Scene();
        MaterialSecureTextField.SetIsSecure(scene.Field, false);
        Assert.True(MaterialSecureTextField.GetIsSecure(scene.Field));
        scene.Type("ab"); scene.Field.TextObfuscationMode = TextObfuscationMode.Visible;
        var peer = ControlAutomationPeer.CreatePeerForElement(scene.Field)!;
        var value = Assert.IsAssignableFrom<IValueProvider>(peer);
        Assert.Equal(string.Empty, value.Value);
        var changes = new List<object?>();
        peer.PropertyChanged += (_, e) => changes.Add(e.NewValue);
        scene.Field.Text = "xyz"; Assert.DoesNotContain("xyz", changes);
        var request = new TextInputMethodClientRequestedEventArgs { RoutedEvent = InputElement.TextInputMethodClientRequestedEvent };
        scene.Field.RaiseEvent(request);
        Assert.NotNull(request.Client); Assert.False(request.Client.SupportsSurroundingText);
        Assert.Equal(string.Empty, request.Client.SurroundingText);
        Assert.True(request.Client.SupportsPreedit);
        request.Client.SetPreeditText("q", 1); scene.Window.UpdateLayout();
        Assert.Contains("q", scene.Display);
        request.Client.SetPreeditText(null);
        scene.Field.TextObfuscationMode = TextObfuscationMode.Hidden;
        request.Client.SetPreeditText("q", 1); Assert.Equal("••••", scene.Display);
    }

    [AvaloniaFact]
    public void AutomationWritesAreUserEditsAndRespectReadonlyAndDisabled()
    {
        using var scene = new Scene(TextObfuscationMode.RevealLastTyped);
        var value = Assert.IsAssignableFrom<IValueProvider>(ControlAutomationPeer.CreatePeerForElement(scene.Field));
        scene.Type("a"); value.SetValue("test"); Assert.Equal("••••", scene.Display);
        value.SetValue("z"); Assert.Equal("z", scene.Display);
        value.SetValue(string.Empty); Assert.Equal(string.Empty, scene.Display);
        scene.Field.Text = "fixed"; scene.Field.IsReadOnly = true; value.SetValue("new"); Assert.Equal("fixed", scene.Field.Text);
        scene.Field.IsReadOnly = false; scene.Field.IsEnabled = false; value.SetValue("new"); Assert.Equal("fixed", scene.Field.Text);
    }

    [AvaloniaFact]
    public void PreeditInsertionCannotRevealAnOlderCommittedSecretCharacter()
    {
        using var scene = new Scene(TextObfuscationMode.RevealLastTyped);
        scene.Field.Text = "abc"; scene.Field.CaretIndex = 3; scene.Type("d");
        Assert.Equal("•••d", scene.Display);
        scene.Field.CaretIndex = 0;
        var request = new TextInputMethodClientRequestedEventArgs { RoutedEvent = InputElement.TextInputMethodClientRequestedEvent };
        scene.Field.RaiseEvent(request);
        request.Client!.SetPreeditText("x", 1);
        Assert.Equal("x••••", scene.Display);
        Assert.Equal("abcd", scene.Field.Text);
        Assert.Equal(string.Empty, request.Client.SurroundingText);
        request.Client.SetPreeditText("😀", 2); Assert.Equal("•••••", scene.Display);
        request.Client.SetPreeditText(null); Assert.Equal("••••", scene.Display);
        scene.Advance(1500); Assert.Equal("••••", scene.Display);
    }

    [AvaloniaFact]
    public void PreeditAfterSurrogateOnlyExposesCompositionInProjectedRuns()
    {
        using var scene = new Scene(TextObfuscationMode.RevealLastTyped);
        scene.Field.Text = "😀ab";
        scene.Field.CaretIndex = 2;
        var request = new TextInputMethodClientRequestedEventArgs { RoutedEvent = InputElement.TextInputMethodClientRequestedEvent };
        scene.Field.RaiseEvent(request);
        request.Client!.SetPreeditText("x", 1);

        Assert.Equal("•x••", scene.Display);
        var presenter = scene.Field.GetVisualDescendants().OfType<SecureTextPresenter>().Single();
        string RunText() => string.Concat(presenter.TextLayout.TextLines.SelectMany(line => line.TextRuns)
            .Select(run => run.Text.ToString()));
        Assert.Equal("••x••", RunText());
        scene.Advance(1500);
        Assert.Equal("••••", scene.Display);
        Assert.Equal("•••••", RunText());
        Assert.Equal("😀ab", scene.Field.Text);
        Assert.Equal(string.Empty, request.Client.SurroundingText);
    }

    [AvaloniaFact]
    public void PreeditReplacementKeepsDeadlineAndCommitAfterClearStartsAnother()
    {
        using var scene = new Scene(TextObfuscationMode.RevealLastTyped);
        scene.Field.Text = "😀secret";
        scene.Field.CaretIndex = 2;
        var request = new TextInputMethodClientRequestedEventArgs { RoutedEvent = InputElement.TextInputMethodClientRequestedEvent };
        scene.Field.RaiseEvent(request);
        request.Client!.SetPreeditText("x", 1);
        Assert.Equal("•x••••••", scene.Display);
        scene.Advance(1000);
        request.Client.SetPreeditText("y", 1);
        Assert.Equal("•y••••••", scene.Display);
        scene.Advance(500);
        Assert.Equal("••••••••", scene.Display);
        request.Client.SetPreeditText(null);
        Assert.Equal("•••••••", scene.Display);
        scene.Field.CaretIndex = 0;
        request.Client.SetPreeditText("z", 1);
        scene.Advance(1000);
        request.Client.SetPreeditText(null);
        Assert.Equal("•••••••", scene.Display);
        scene.Type("z");
        scene.Advance(500);
        Assert.Equal("z•••••••", scene.Display);
        scene.Advance(1000);
        Assert.Equal("••••••••", scene.Display);
    }

    [AvaloniaFact]
    public void SystemTransitionAndNativeUndoRedoKeepTheOriginalRevealDeadline()
    {
        using var scene = new Scene(TextObfuscationMode.RevealLastTyped);
        scene.Field.Text = "a"; scene.Field.CaretIndex = 1; scene.Type("b");
        scene.Advance(500);
        scene.Window.KeyPress(Key.Z, RawInputModifiers.Control, PhysicalKey.None, null);
        scene.Window.KeyRelease(Key.Z, RawInputModifiers.Control, PhysicalKey.None, null);
        Assert.Equal("a", scene.Field.Text); Assert.Equal("•", scene.Display);
        scene.Advance(500);
        scene.Window.KeyPress(Key.Y, RawInputModifiers.Control, PhysicalKey.None, null);
        scene.Window.KeyRelease(Key.Y, RawInputModifiers.Control, PhysicalKey.None, null);
        Assert.Equal("ab", scene.Field.Text); Assert.Equal("•b", scene.Display);
        scene.Field.TextObfuscationMode = TextObfuscationMode.System; Assert.Equal("•b", scene.Display);
        scene.Advance(499); Assert.Equal("•b", scene.Display);
        scene.Advance(1); Assert.Equal("••", scene.Display);
        scene.Type("c"); Assert.Equal("•••", scene.Display);
    }

    [AvaloniaTheory]
    [InlineData(FlowDirection.LeftToRight)]
    [InlineData(FlowDirection.RightToLeft)]
    public void SupplementaryMaskKeepsNativeCaretHitTestingSelectionAndDeletion(FlowDirection direction)
    {
        using var scene = new Scene();
        scene.Field.FlowDirection = direction;
        scene.Field.TextObfuscationMode = TextObfuscationMode.Hidden;
        scene.Field.Text = "A😀B";
        Assert.Equal("•••", scene.Display);
        var presenter = scene.Field.GetVisualDescendants().OfType<SecureTextPresenter>().Single();
        var line = Assert.Single(presenter.TextLayout.TextLines);
        Assert.Equal(3, line.TextRuns.OfType<ShapedTextRun>().Sum(run => run.ShapedBuffer.Length));
        var before = line.GetDistanceFromCharacterHit(new CharacterHit(1, 0));
        var after = line.GetDistanceFromCharacterHit(new CharacterHit(3, 0));
        Assert.True(Math.Abs(after - before) > 0);
        foreach (var fraction in new[] { 0.2, 0.8 })
        {
            var hit = line.GetCharacterHitFromDistance(before + (after - before) * fraction);
            Assert.Contains(hit.FirstCharacterIndex + hit.TrailingLength, new[] { 1, 3 });
        }
        var next = line.GetNextCaretCharacterHit(new CharacterHit(1, 0));
        Assert.Equal(3, next.FirstCharacterIndex + next.TrailingLength);
        scene.Field.CaretIndex = 1;
        var forward = direction == FlowDirection.LeftToRight ? Key.Right : Key.Left;
        var backward = direction == FlowDirection.LeftToRight ? Key.Left : Key.Right;
        scene.Window.KeyPress(forward, RawInputModifiers.None, PhysicalKey.None, null);
        scene.Window.KeyRelease(forward, RawInputModifiers.None, PhysicalKey.None, null);
        Assert.Equal(3, scene.Field.CaretIndex);
        scene.Window.KeyPress(backward, RawInputModifiers.None, PhysicalKey.None, null);
        scene.Window.KeyRelease(backward, RawInputModifiers.None, PhysicalKey.None, null);
        Assert.Equal(1, scene.Field.CaretIndex);
        scene.Field.SelectionStart = 1; scene.Field.SelectionEnd = 3;
        scene.Window.UpdateLayout();
        var selected = presenter.TextLayout.HitTestTextRange(1, 2).ToArray();
        Assert.Single(selected); Assert.Equal(Math.Abs(after - before), selected[0].Width, precision: 5);
        scene.Field.CaretIndex = 3;
        scene.Window.KeyPress(Key.Back, RawInputModifiers.None, PhysicalKey.None, null);
        scene.Window.KeyRelease(Key.Back, RawInputModifiers.None, PhysicalKey.None, null);
        Assert.Equal("AB", scene.Field.Text);
        scene.Field.Text = "A😀B"; scene.Field.SelectionStart = 1; scene.Field.SelectionEnd = 3;
        scene.Field.TextObfuscationMode = TextObfuscationMode.RevealLastTyped;
        scene.Type("x"); Assert.Equal("AxB", scene.Field.Text); Assert.Equal("•x•", scene.Display);
    }

    [AvaloniaTheory]
    [InlineData(TextInputReturnKeyType.Default, false, false)]
    [InlineData(TextInputReturnKeyType.Return, false, false)]
    [InlineData(TextInputReturnKeyType.Search, true, false)]
    [InlineData(TextInputReturnKeyType.Send, true, false)]
    [InlineData(TextInputReturnKeyType.Go, true, false)]
    [InlineData(TextInputReturnKeyType.Done, true, false)]
    [InlineData(TextInputReturnKeyType.Next, true, true)]
    [InlineData(TextInputReturnKeyType.Previous, true, true)]
    public void KeyboardActionCanReplaceOrDelegateTheConfiguredReturnKey(
        TextInputReturnKeyType action, bool callsHandler, bool movesFocus)
    {
        using var scene = new Scene();
        var previous = new Button { Content = "Before" };
        scene.Panel.Children.Insert(0, previous);
        TextInputOptions.SetReturnKeyType(scene.Field, action);
        var count = 0;
        var forward = false;
        MaterialTextField.SetKeyboardActionHandler(scene.Field, (_, args) =>
        {
            Assert.Equal(action, args.Action);
            count++;
            if (forward) args.PerformDefaultAction();
        });
        scene.Type("x");
        scene.Window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        scene.Window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        Assert.True(scene.Field.IsFocused);
        Assert.Equal(callsHandler ? 1 : 0, count);
        forward = true;
        scene.Window.KeyPress(Key.Enter, RawInputModifiers.Shift, PhysicalKey.Enter, null);
        scene.Window.KeyRelease(Key.Enter, RawInputModifiers.Shift, PhysicalKey.Enter, null);
        Assert.Equal(callsHandler ? 2 : 0, count);
        Assert.Equal(movesFocus, (action == TextInputReturnKeyType.Previous ? previous : scene.Other).IsFocused);
        Assert.Equal("x", scene.Field.Text);
    }

    [AvaloniaFact]
    public void SubmitHonorsReadOnlyModifiersAndLiveReturnKeyChanges()
    {
        using var scene = new Scene(outlined: true);
        void Enter(RawInputModifiers modifiers = RawInputModifiers.None)
        {
            scene.Window.KeyPress(Key.Enter, modifiers, PhysicalKey.Enter, null);
            scene.Window.KeyRelease(Key.Enter, modifiers, PhysicalKey.Enter, null);
        }

        TextInputOptions.SetReturnKeyType(scene.Field, TextInputReturnKeyType.Next);
        scene.Field.IsReadOnly = true;
        Enter();
        Assert.True(scene.Field.IsFocused);
        scene.Field.IsReadOnly = false;
        Enter(OperatingSystem.IsMacOS() ? RawInputModifiers.Meta : RawInputModifiers.Alt);
        Assert.True(scene.Field.IsFocused);
        Enter();
        Assert.True(scene.Other.IsFocused);
        scene.Field.Focus();
        var bubbled = 0;
        scene.Panel.KeyDown += (_, args) => { if (args.Key == Key.Enter) bubbled++; };
        TextInputOptions.SetReturnKeyType(scene.Field, TextInputReturnKeyType.Search);
        Enter();
        Assert.Equal(1, bubbled);
        TextInputOptions.SetReturnKeyType(scene.Field, TextInputReturnKeyType.Done);
        Enter();
        Assert.Equal(1, bubbled);
        Assert.True(scene.Field.IsFocused);
    }

    private sealed class Scene : IDisposable
    {
        public ManualTimeProvider Time { get; } = new(Dispatcher.UIThread.VerifyAccess);
        public AnimationTestWindow Window { get; }
        public SecureTextField Field { get; } = new();
        public Button Other { get; } = new() { Content = "Other" };
        public StackPanel Panel { get; } = new();
        public string Display
        {
            get
            {
                Window.UpdateLayout();
                return Field.GetVisualDescendants().OfType<SecureTextPresenter>().Single().DisplayedText;
            }
        }
        public Scene(TextObfuscationMode? mode = null, bool outlined = false)
        {
            if (mode is { } value) Field.TextObfuscationMode = value;
            Window = new AnimationTestWindow(null, Time) { Width = 420, Height = 200 };
            Window.Styles.Add(new MaterialTheme());
            if (outlined) Field.Theme = (ControlTheme)Window.FindResource("MaterialOutlinedSecureTextFieldTheme")!;
            Panel.Children.Add(Field); Panel.Children.Add(Other); Window.Content = Panel;
            Window.Show(); Window.UpdateLayout(); Field.Focus();
        }
        public void Type(string value) { Window.KeyTextInput(value); Window.UpdateLayout(); }
        public void Advance(int milliseconds) { Time.AdvanceBy(TimeSpan.FromMilliseconds(milliseconds)); Dispatcher.UIThread.RunJobs(); }
        public void Dispose()
        {
            Window.Close(); Dispatcher.UIThread.RunJobs();
            Assert.Equal(0, Time.ActiveTimerCount);
            Assert.Null(Window.AnimationRoot.Diagnostics.LastError);
        }
    }
}
