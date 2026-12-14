using System.Globalization;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Xunit;
using DatePicker = Material3Expressive.Components.DatePicker;

namespace Material3Expressive.Tests;

public class DateInputTypingTests
{
    private static readonly DateOnly LeapDay = new(2024, 2, 29);

    [AvaloniaTheory]
    [InlineData("en-US", "02292024", "02/29/2024", 2, 5)]
    [InlineData("de-DE", "29022024", "29.02.2024", 2, 5)]
    [InlineData("zh-CN", "20240229", "2024/02/29", 4, 7)]
    public void EveryNativeEditPublishesOneFormattedValueAndMapsItsDigitBoundary(
        string culture, string raw, string expected, int first, int second)
    {
        using var clock = new MotionTestClockScope();
        var (window, picker, editor) = Show(culture);
        try
        {
            var display = editor.GetVisualDescendants().OfType<TextPresenter>().Single();
            for (var i = 1; i <= raw.Length; i++)
            {
                window.KeyTextInput(raw[i - 1].ToString());
                Dispatcher.UIThread.RunJobs();
                var length = i + (i >= first ? 1 : 0) + (i >= second - 1 ? 1 : 0);
                Assert.Equal(expected[..length], editor.Text);
                Assert.Equal(editor.Text, display.Text);
                // DateVisualTransformation.originalToTransformed uses both pattern indices.
                var caret = i < first ? i : i < second ? i + 1 : i + 2;
                Assert.Equal((caret, caret, caret), (editor.CaretIndex, editor.SelectionStart, editor.SelectionEnd));
                Assert.Equal(i == raw.Length ? LeapDay : null, picker.SelectedDate);
                // SimpleDateFormat parses a one-digit final day. The year-first
                // case has no error for 2024022 and still has no selection.
                bool validShortDay = culture == "zh-CN" && i == 7;
                Assert.Equal(i != raw.Length && !validShortDay, MaterialTextField.GetIsError(editor));
                if (culture == "en-US" && i == 6)
                    Assert.Equal("Date out of expected year range 1900 - 2100", MaterialTextField.GetErrorMessage(editor));
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ShortFinalFieldValidatesButDoesNotCommitAnOtherwiseSelectableDate()
    {
        using var clock = new MotionTestClockScope();
        var (window, picker, editor) = Show("zh-CN");
        try
        {
            picker.IsDateSelectable = date => date != new DateOnly(2024, 2, 2);
            window.KeyTextInput("2024022");
            Assert.Null(picker.SelectedDate);
            Assert.True(MaterialTextField.GetIsError(editor));
            Assert.Contains("2024", MaterialTextField.GetErrorMessage(editor));
            picker.IsDateSelectable = null;
            Assert.False(MaterialTextField.GetIsError(editor));
            Assert.Null(picker.SelectedDate);
            window.KeyTextInput("9");
            Assert.Equal(LeapDay, picker.SelectedDate);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void LeftRightAndShiftCrossDelimitersWithoutExtraKeyPresses()
    {
        using var clock = new MotionTestClockScope();
        var (window, picker, editor) = Show(date: LeapDay);
        try
        {
            foreach (var position in new[] { 9, 8, 7, 5, 4, 3, 1, 0 })
            {
                Press(Key.Left);
                Assert.Equal(position, editor.CaretIndex);
            }
            Press(Key.Right);
            Press(Key.Right, RawInputModifiers.Shift);
            Assert.Equal((1, 3), (editor.SelectionStart, editor.SelectionEnd));
            Press(Key.Right, RawInputModifiers.Shift);
            Assert.Equal((1, 4), (editor.SelectionStart, editor.SelectionEnd));
            window.KeyTextInput("22");
            Assert.Equal(LeapDay, picker.SelectedDate);
            Assert.Equal(4, editor.CaretIndex);
            editor.SelectAll();
            Press(Key.Back);
            Assert.Equal("", editor.Text);
            Assert.False(MaterialTextField.GetIsError(editor));
            Assert.Null(picker.SelectedDate);
        }
        finally { window.Close(); }

        void Press(Key key, RawInputModifiers modifiers = RawInputModifiers.None)
        {
            window.KeyPress(key, modifiers, PhysicalKey.None, null);
            window.KeyRelease(key, modifiers, PhysicalKey.None, null);
        }
    }

    [AvaloniaFact]
    public void SynchronousTextInputAndUndoDoNotSeeAnUnformattedPresenter()
    {
        using var clock = new MotionTestClockScope();
        var (window, picker, editor) = Show();
        try
        {
            var display = editor.GetVisualDescendants().OfType<TextPresenter>().Single();
            foreach (char digit in "02292024")
                editor.RaiseEvent(new TextInputEventArgs { RoutedEvent = InputElement.TextInputEvent, Text = digit.ToString() });
            Assert.Equal("02/29/2024", editor.Text);
            Assert.Equal(editor.Text, display.Text);
            Assert.Equal(10, editor.CaretIndex);
            Assert.Equal(LeapDay, picker.SelectedDate);
            editor.SelectAll();
            window.KeyTextInput("03012024");
            Assert.Equal(LeapDay.AddDays(1), picker.SelectedDate);
            editor.Undo();
            Assert.Equal(LeapDay, picker.SelectedDate);
            Assert.Equal("02/29/2024", display.Text);
            editor.Redo();
            Assert.Equal(LeapDay.AddDays(1), picker.SelectedDate);
            Assert.Equal("03/01/2024", display.Text);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("02/29/2024x", true)]
    [InlineData("022920249", true)]
    [InlineData("02/29/20249", false)]
    [InlineData("no", false)]
    public async Task InvalidReplacementCannotCommitAPrefixOrLoseTheSelection(string value, bool paste)
    {
        using var clock = new MotionTestClockScope();
        var (window, picker, editor) = Show(date: LeapDay.AddDays(1));
        try
        {
            editor.SelectAll();
            var before = (editor.CaretIndex, editor.SelectionStart, editor.SelectionEnd);
            if (paste)
            {
                await window.Clipboard!.SetTextAsync(value);
                editor.Paste();
            }
            else window.KeyTextInput(value);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(LeapDay.AddDays(1), picker.SelectedDate);
            Assert.Equal("03/01/2024", editor.Text);
            Assert.Equal(editor.Text, editor.GetVisualDescendants().OfType<TextPresenter>().Single().Text);
            Assert.Equal(before, (editor.CaretIndex, editor.SelectionStart, editor.SelectionEnd));
            Assert.False(editor.CanUndo);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task FormattedPasteCutAndAutomationRespectOneFilterAndAnExternalDateResetsUndo()
    {
        using var clock = new MotionTestClockScope();
        var (window, picker, editor) = Show();
        try
        {
            await window.Clipboard!.SetTextAsync("02/29/2024");
            editor.Paste();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(LeapDay, picker.SelectedDate);
            var provider = Assert.IsAssignableFrom<IValueProvider>(ControlAutomationPeer.CreatePeerForElement(editor));
            Assert.Equal("02/29/2024", provider.Value);
            provider.SetValue("03/01/2024x");
            Assert.Equal(LeapDay, picker.SelectedDate);
            Assert.Equal("02/29/2024", provider.Value);
            editor.SelectionStart = 3;
            editor.SelectionEnd = 5;
            editor.Cut();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("29", await window.Clipboard!.TryGetTextAsync());
            Assert.Equal("02/20/24", editor.Text);
            Assert.Null(picker.SelectedDate);
            window.KeyPress(Key.Z, RawInputModifiers.Control, PhysicalKey.Z, "z");
            window.KeyRelease(Key.Z, RawInputModifiers.Control, PhysicalKey.Z, "z");
            Assert.Equal(LeapDay, picker.SelectedDate);
            picker.SelectedDate = LeapDay.AddDays(1);
            Assert.Equal("03/01/2024", provider.Value);
            Assert.False(editor.CanUndo);
            Assert.False(editor.CanRedo);
            Assert.False(((StateTextField)editor).CanUndo);
            Assert.False(((StateTextField)editor).CanRedo);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(Key.Back, 3, "02/92/024", 1)]
    [InlineData(Key.Delete, 2, "02/92/024", 3)]
    [InlineData(Key.Back, 6, "02/22/024", 4)]
    [InlineData(Key.Delete, 5, "02/29/024", 5)]
    public void DeleteNextToADelimiterRemovesExactlyOneDigit(Key key, int caret, string expected, int position)
    {
        using var clock = new MotionTestClockScope();
        var (window, picker, editor) = Show(date: LeapDay);
        try
        {
            editor.CaretIndex = caret;
            window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
            window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(expected, editor.Text);
            Assert.Equal(position, editor.CaretIndex);
            Assert.Null(picker.SelectedDate);
            editor.Undo();
            Assert.Equal(LeapDay, picker.SelectedDate);
            editor.Redo();
            Assert.Equal(expected, editor.Text);
        }
        finally { window.Close(); }
    }

    private static (Window, DatePicker, TextBox) Show(string culture = "en-US", DateOnly? date = null)
    {
        var picker = new DatePicker
        {
            DisplayMode = DatePickerDisplayMode.Input, SelectedDate = date,
            Culture = CultureInfo.GetCultureInfo(culture), AutoFocusInput = false
        };
        var window = DialogTests.Show(picker);
        var editor = picker.GetVisualDescendants().OfType<TextBox>().Single();
        editor.Focus();
        return (window, picker, editor);
    }
}
