using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Input.TextInput;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Xunit;

namespace Material3Expressive.Tests;

public class StyledClusterEditingTests
{
    private const string Accent = "Ae\u0301B";

    [AvaloniaTheory]
    [InlineData(Key.Q, PhysicalKey.Q, null, "AeQ\u0301B", 3, 2)]
    [InlineData(Key.Back, PhysicalKey.Backspace, null, "A\u0301B", 1, 2)]
    [InlineData(Key.Delete, PhysicalKey.Delete, null, "AeB", 2, 2)]
    [InlineData(Key.Left, PhysicalKey.ArrowLeft, "e", "AQ\u0301B", 2, 1)]
    [InlineData(Key.Right, PhysicalKey.ArrowRight, "\u0301", "AeQB", 3, 3)]
    public async Task ClickingBetweenDifferentlyWeightedScalarsPreservesEditingAndUndo(
        Key key, PhysicalKey physical, string? copied, string expected, int cursor, int undoEnd)
    {
        using var clock = new MotionTestClockScope();
        var mirror = new TextBox { Text = Accent };
        var field = new SearchBarInputField { OutputTransformation = b =>
        {
            if (b.Length >= 3) b.AddStyle(new() { FontWeight = FontWeight.Bold }, 2, 3);
        }};
        field.Bind(TextBox.TextProperty, new Binding(nameof(TextBox.Text)) { Source = mirror, Mode = BindingMode.TwoWay });
        var window = DialogTests.Show(field);
        try
        {
            field.Focus();
            ClickTrailingHalf(window, field, 1, 2);
            Assert.Equal(new TextSelection(2, 2), field.EditingState.Selection);
            if (copied is not null)
            {
                Press(window, key, physical, RawInputModifiers.Shift);
                Assert.Equal(new TextSelection(2, undoEnd), field.EditingState.Selection);
                Press(window, Key.C, PhysicalKey.C, RawInputModifiers.Control);
                Assert.Equal(copied, await window.Clipboard!.TryGetTextAsync());
            }
            if (copied is not null || key == Key.Q) window.KeyTextInput("Q");
            else Press(window, key, physical);
            Assert.Equal((expected, expected, new TextSelection(cursor, cursor)),
                (field.EditingState.Text, mirror.Text, field.EditingState.Selection));
            Press(window, Key.Z, PhysicalKey.Z, RawInputModifiers.Control);
            Assert.Equal((Accent, Accent, new TextSelection(2, undoEnd)),
                (field.EditingState.Text, mirror.Text, field.EditingState.Selection));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void AnInsertedWeightedAccentKeepsSourceOffsetsAndDeletionAffinity()
    {
        using var clock = new MotionTestClockScope();
        var field = new StateTextField { EditingState = new TextFieldState("AeB", new(0, 0)), OutputTransformation = b =>
        {
            var index = b.ToString().IndexOf('e');
            if (index < 0) return;
            b.Insert(index + 1, "\u0301");
            b.AddStyle(new() { FontWeight = FontWeight.Bold }, index + 1, index + 2);
        }};
        var window = DialogTests.Show(field);
        try
        {
            field.Focus();
            ClickTrailingHalf(window, field, 1, 2);
            Check("AeB", Accent, 2, 2);
            window.KeyTextInput("Q");
            Check("AeQB", "Ae\u0301QB", 3, 4);
            Press(window, Key.Z, PhysicalKey.Z, RawInputModifiers.Control);
            Check("AeB", Accent, 2, 2);
            Press(window, Key.Delete, PhysicalKey.Delete);
            Check("AeB", Accent, 2, 2);
            Press(window, Key.Right, PhysicalKey.ArrowRight);
            Check("AeB", Accent, 2, 3);
            Press(window, Key.Left, PhysicalKey.ArrowLeft);
            Check("AeB", Accent, 1, 1);
            Press(window, Key.Delete, PhysicalKey.Delete);
            Check("AB", "AB", 1, 1);
            Press(window, Key.Z, PhysicalKey.Z, RawInputModifiers.Control);
            Check("AeB", Accent, 1, 1);
        }
        finally { window.Close(); }

        void Check(string raw, string display, int sourceCursor, int displayCursor)
        {
            Assert.Equal((raw, display), (field.EditingState.Text, field.PresentedText));
            Assert.Equal(new TextSelection(sourceCursor, sourceCursor), field.EditingState.Selection);
            Assert.Equal(new TextSelection(displayCursor, displayCursor), field.PresentedSelection);
        }
    }

    [AvaloniaFact]
    public void OrdinaryArrowsAndForwardDeleteCrossTheWholeStyledGraphemeAfterFormatting()
    {
        using var clock = new MotionTestClockScope();
        var field = new StateTextField { EditingState = new TextFieldState(Accent, new(1, 1)), OutputTransformation = b =>
        {
            b.Insert(0, "[");
            if (b.Length >= 4) b.AddStyle(new() { FontWeight = FontWeight.Bold }, 3, 4);
        }};
        var window = DialogTests.Show(field);
        try
        {
            field.Focus();
            field.EditingState.Edit(b => b.Selection = new(1, 1));
            Press(window, Key.Right, PhysicalKey.ArrowRight);
            Assert.Equal(new TextSelection(3, 3), field.EditingState.Selection);
            Press(window, Key.Left, PhysicalKey.ArrowLeft);
            Assert.Equal(new TextSelection(1, 1), field.EditingState.Selection);
            Press(window, Key.Delete, PhysicalKey.Delete);
            Assert.Equal(("AB", "[AB"), (field.Text, field.PresentedText));
            Press(window, Key.Z, PhysicalKey.Z, RawInputModifiers.Control);
            Assert.Equal((Accent, new TextSelection(1, 1)), (field.Text, field.EditingState.Selection));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(1, 2, false)]
    [InlineData(2, 3, false)]
    [InlineData(1, 2, true)]
    [InlineData(2, 3, true)]
    public async Task AStyleOnOneSurrogateKeepsTheEmojiIntactForPointerKeyboardAndClipboard(int start, int end, bool search)
    {
        using var clock = new MotionTestClockScope();
        const string text = "A😀B";
        StateTextField field = search ? new SearchBarInputField { State = new SearchBarState() } : new StateTextField();
        field.EditingState = new TextFieldState(text);
        field.OutputTransformation = b =>
        {
            if (b.Length >= end) b.AddStyle(new() { FontWeight = FontWeight.Bold, Foreground = Colors.Red }, start, end);
        };
        var window = DialogTests.Show(field);
        try
        {
            field.Focus();
            ClickTrailingHalf(window, field, 1, 3);
            Assert.Equal(new TextSelection(3, 3), field.EditingState.Selection);
            Press(window, Key.Delete, PhysicalKey.Delete);
            Assert.Equal("A😀", field.Text);
            Press(window, Key.Z, PhysicalKey.Z, RawInputModifiers.Control);
            Assert.Equal((text, new TextSelection(3, 3)), (field.Text, field.EditingState.Selection));
            Press(window, Key.Left, PhysicalKey.ArrowLeft, RawInputModifiers.Shift);
            Assert.Equal(new TextSelection(3, 1), field.EditingState.Selection);
            Press(window, Key.C, PhysicalKey.C, RawInputModifiers.Control);
            Assert.Equal("😀", await window.Clipboard!.TryGetTextAsync());
            window.KeyTextInput("Q");
            Assert.Equal("AQB", field.Text);
            Press(window, Key.Z, PhysicalKey.Z, RawInputModifiers.Control);
            Assert.Equal((text, new TextSelection(3, 1)), (field.Text, field.EditingState.Selection));
        }
        finally { window.Close(); }
    }

    private static void ClickTrailingHalf(Window window, StateTextField field, int start, int end)
    {
        var presenter = field.FindDescendantOfType<SecureTextPresenter>()!;
        var line = presenter.TextLayout.TextLines[0];
        var left = line.GetDistanceFromCharacterHit(new CharacterHit(start));
        var right = line.GetDistanceFromCharacterHit(new CharacterHit(end));
        Assert.True(right > left);
        var point = presenter.TranslatePoint(new Point(left + (right - left) * .75, presenter.CursorRectangle.Center.Y), window)!.Value;
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
    }

    private static void Press(Window window, Key key, PhysicalKey physical, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        window.KeyPress(key, modifiers, physical, null);
        window.KeyRelease(key, modifiers, physical, null);
        Dispatcher.UIThread.RunJobs();
    }
}
