using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Xunit;

namespace Material3Expressive.Tests;

public sealed class TimeInputClockFormatTests
{
    [AvaloniaTheory]
    [InlineData(false, false, 14, "03", 15, TimeSelection.Minute)]
    [InlineData(true, false, 14, "03", 15, TimeSelection.Minute)]
    [InlineData(false, false, 2, "13", 2, TimeSelection.Hour)]
    [InlineData(true, false, 2, "13", 2, TimeSelection.Hour)]
    [InlineData(false, true, 2, "22", 22, TimeSelection.Minute)]
    [InlineData(true, true, 2, "22", 22, TimeSelection.Minute)]
    [InlineData(false, false, 14, "", 12, TimeSelection.Hour)]
    [InlineData(true, false, 14, "", 12, TimeSelection.Hour)]
    public void PendingEditUsesFormatAndPeriodAtInputTime(bool shared, bool clock24, int hour, string text,
        int expectedHour, TimeSelection selection)
    {
        using var clock = new MotionTestClockScope();
        var picker = new TimeInput { SelectedTime = new(hour, 30), Is24Hour = clock24 };
        if (shared) picker.State = new TimePickerState(hour, 30, clock24);
        var window = DialogTests.Show(picker);
        try
        {
            var field = Editor(picker);
            var provider = Assert.IsAssignableFrom<IValueProvider>(ControlAutomationPeer.CreatePeerForElement(field));
            provider.SetValue(text);
            if (shared) picker.State!.Is24Hour = !clock24;
            else picker.Is24Hour = !clock24;
            Flush(window);
            Assert.Equal(new TimeOnly(expectedHour, 30), picker.SelectedTime);
            Assert.True(picker.IsInputValid);
            Assert.Equal(selection, picker.Selection);
            Assert.Equal(text, field.Text);
            if (shared && text == "13") Assert.Equal(13, picker.State!.HourInput);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void PendingReplacementUsesTheFinalCaretAndTheLatestEditingFormat(bool shared)
    {
        using var clock = new MotionTestClockScope();
        var picker = new TimeInput { Is24Hour = false, SelectedTime = new(14, 30), TouchExplorationEnabled = true };
        if (shared) picker.State = new TimePickerState(14, 30, false);
        var window = DialogTests.Show(picker);
        try
        {
            var field = Editor(picker);
            field.Clear();
            field.SelectedText = "123";
            picker.Is24Hour = true;
            Flush(window);
            Assert.Equal("3", field.Text);
            Assert.Equal(new TimeOnly(15, 30), picker.SelectedTime);

            picker.Is24Hour = false;
            field.Text = "04";
            picker.Is24Hour = true;
            field.Text = "05";
            Flush(window);
            Assert.Equal("05", field.Text);
            Assert.Equal(new TimeOnly(5, 30), picker.SelectedTime);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false, 14, "02", 2)]
    [InlineData(true, 14, "02", 2)]
    [InlineData(false, 2, "13", 13)]
    [InlineData(true, 2, "13", 13)]
    public void ExplicitlyReplacingTheSameDigitsAfterFormatChangeCommitsTheNewMeaning(bool shared, int hour, string text, int expected)
    {
        using var clock = new MotionTestClockScope();
        var picker = new TimeInput { SelectedTime = new(hour, 30), Is24Hour = false, TouchExplorationEnabled = true };
        if (shared) picker.State = new TimePickerState(hour, 30, false);
        var window = DialogTests.Show(picker);
        try
        {
            var field = Editor(picker);
            field.Text = text;
            Flush(window);
            picker.Is24Hour = true;
            Flush(window);
            Assert.Equal(new TimeOnly(hour, 30), picker.SelectedTime);
            Assert.Equal(text, field.Text);
            field.Clear();
            field.SelectedText = text;
            Flush(window);
            Assert.Equal(new TimeOnly(expected, 30), picker.SelectedTime);
            Assert.Equal(text, field.Text);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ExternalTimeChangeReplacesOnlyTheEditedComponentThatActuallyChanged(bool shared, bool updateHour)
    {
        using var clock = new MotionTestClockScope();
        var picker = new TimeInput { Is24Hour = false, SelectedTime = new(14, 30), TouchExplorationEnabled = true };
        if (shared) picker.State = new TimePickerState(14, 30, false);
        var window = DialogTests.Show(picker);
        try
        {
            var field = Editor(picker);
            field.Text = "03";
            picker.Is24Hour = true;
            picker.SelectedTime = new TimeOnly(updateHour ? 5 : 14, 41);
            Flush(window);
            Assert.Equal(new TimeOnly(updateHour ? 5 : 15, 41), picker.SelectedTime);
            Assert.Equal(updateHour ? "05" : "03", field.Text);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void EarlierStateSubscriberCanChangeTimeAndFocusDuringFormatChange()
    {
        using var clock = new MotionTestClockScope();
        var state = new TimePickerState(14, 30, false);
        state.PropertyChanged += (_, _) =>
        {
            if (!state.Is24Hour || state.Selection == TimeSelection.Minute) return;
            state.Selection = TimeSelection.Minute;
            state.Minute = 41;
        };
        var picker = new TimeInput { State = state };
        var window = DialogTests.Show(picker);
        try
        {
            state.Is24Hour = true;
            Flush(window);
            Assert.Equal(new TimeOnly(14, 41), picker.SelectedTime);
            Assert.Equal(TimeSelection.Minute, picker.Selection);
            Assert.Equal("41", Editor(picker).Text);
            Assert.True(Editor(picker).IsFocused);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ReplacedEditorCannotChangeTheNewDraftSelection()
    {
        using var clock = new MotionTestClockScope();
        var picker = new TimeInput { State = new TimePickerState(2, 30, false) };
        var window = DialogTests.Show(picker);
        try
        {
            var old = Editor(picker);
            picker.State = new TimePickerState(2, 45, true);
            Flush(window);
            var field = Editor(picker);
            Assert.NotSame(old, field);
            var selection = (field.SelectionStart, field.SelectionEnd);
            old.SelectAll();
            field.Text = "x";
            Flush(window);
            Assert.Equal("02", field.Text);
            Assert.Equal(selection, (field.SelectionStart, field.SelectionEnd));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void RemovedPeriodPeerCannotSelectAfterFormatSwitch(bool sideColumn)
    {
        using var clock = new MotionTestClockScope();
        var picker = new TimeInput { Is24Hour = false, SelectedTime = new(2, 30) };
        if (sideColumn) { picker.Variant = TimePickerVariant.Vibrant; picker.Toggle = new Button { Content = "Mode" }; }
        var window = DialogTests.Show(picker);
        try
        {
            ISelectionItemProvider Pm() => Assert.IsAssignableFrom<ISelectionItemProvider>(
                ControlAutomationPeer.CreatePeerForElement(picker.GetVisualDescendants().OfType<TimePeriodButton>().Last()));
            var old = Pm();
            picker.Is24Hour = true;
            Flush(window);
            old.Select();
            Assert.Equal(new TimeOnly(2, 30), picker.SelectedTime);
            picker.Is24Hour = false;
            Flush(window);
            old.Select();
            Assert.Equal(new TimeOnly(2, 30), picker.SelectedTime);
            Pm().Select();
            Assert.Equal(new TimeOnly(14, 30), picker.SelectedTime);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SwitchingFormatKeepsTheActiveEditorAndItsFocusAnimation(bool shared)
    {
        using var clock = new MotionTestClockScope();
        var toggle = new Border { Width = 24, Height = 24 };
        var picker = new TimeInput { Is24Hour = false, SelectedTime = new(2, 30), Variant = TimePickerVariant.Vibrant, Toggle = toggle };
        if (shared) picker.State = new TimePickerState(2, 30, false);
        var window = DialogTests.Show(picker);
        try
        {
            var editor = Editor(picker);
            var field = editor.GetVisualDescendants().OfType<TextFieldLayout>().Single();
            var side = picker.GetVisualDescendants().OfType<TimeSideControlLayout>().Single();
            var lostFocus = 0;
            editor.LostFocus += (_, _) => lostFocus++;
            clock.SendFrame(TimeSpan.Zero);
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            var before = field.IndicatorThickness;
            Assert.True(before > 1);
            picker.Is24Hour = true;
            Flush(window);
            Assert.Same(editor, Editor(picker));
            Assert.True(editor.IsFocused);
            Assert.Equal(before, field.IndicatorThickness);
            Assert.Single(side.Children);
            Assert.Contains(toggle, side.GetVisualDescendants());
            clock.AdvanceBy(TimeSpan.FromMilliseconds(32));
            Assert.True(field.IndicatorThickness > before);
            picker.Is24Hour = false;
            Flush(window);
            Assert.Same(editor, Editor(picker));
            Assert.Equal(0, lostFocus);
            Assert.Equal(3, side.Children.Count);
            Assert.Contains(toggle, side.GetVisualDescendants());
            Assert.True(side.Children.OfType<TimePeriodButton>().First().IsChecked);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SwitchingFormatDoesNotTakeFocusFromAnOutsideControl(bool sideColumn)
    {
        using var clock = new MotionTestClockScope();
        var picker = new TimeInput { Is24Hour = true, SelectedTime = new(14, 30) };
        if (sideColumn) { picker.Variant = TimePickerVariant.Vibrant; picker.Toggle = new Button { Content = "Mode" }; }
        var outside = new Button { Content = "Other" };
        var window = DialogTests.Show(new StackPanel { Children = { picker, outside } });
        try
        {
            Assert.True(outside.Focus());
            picker.Is24Hour = false;
            Flush(window);
            Assert.True(outside.IsFocused);
            Assert.True(picker.GetVisualDescendants().OfType<TimePeriodButton>().Last().IsChecked);
            picker.Is24Hour = true;
            Flush(window);
            Assert.True(outside.IsFocused);
            Assert.Empty(picker.GetVisualDescendants().OfType<TimePeriodButton>());
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void FormatRevalidatesTheAbsoluteDraftWithoutCommittingItOrReplacingTheDigits(bool shared)
    {
        using var clock = new MotionTestClockScope();
        var picker = new TimeInput { SelectedTime = new(2, 30), Is24Hour = false, TouchExplorationEnabled = true };
        if (shared) picker.State = new TimePickerState(2, 30, false);
        var window = DialogTests.Show(picker);
        try
        {
            var hour = Editor(picker);
            hour.Text = "１３";
            Flush(window);
            Assert.False(picker.IsInputValid);
            hour.SelectionStart = 0;
            hour.SelectionEnd = 1;
            if (shared) picker.State!.Is24Hour = true;
            else picker.Is24Hour = true;
            Flush(window);
            Assert.True(picker.IsInputValid);
            Assert.False(MaterialTextField.GetIsError(hour));
            Assert.Equal(new TimeOnly(2, 30), picker.SelectedTime);
            if (shared) Assert.Equal(13, picker.State!.HourInput);
            Assert.Equal("１３", hour.Text);
            Assert.Equal((0, 1), (hour.SelectionStart, hour.SelectionEnd));
            hour.SelectAll();
            hour.SelectedText = "14";
            Flush(window);
            Assert.Equal(new TimeOnly(14, 30), picker.SelectedTime);
            picker.Is24Hour = false;
            Flush(window);
            Assert.Equal("14", hour.Text);
            Assert.True(picker.GetVisualDescendants().OfType<TimePeriodButton>().Last().IsChecked);
            hour.SelectAll();
            hour.SelectedText = "03";
            Flush(window);
            Assert.Equal(new TimeOnly(15, 30), picker.SelectedTime);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void InactiveHourSelectorChangesFormatWhileMinuteDraftStaysEditable()
    {
        using var clock = new MotionTestClockScope();
        var picker = new TimeInput { State = new TimePickerState(14, 30, false, TimeSelection.Minute) };
        var window = DialogTests.Show(picker);
        try
        {
            var minute = Editor(picker);
            minute.Text = "６７";
            Flush(window);
            var selector = picker.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "PART_HourInputSelector");
            Assert.Equal("02", selector.Content);
            picker.Is24Hour = true;
            Flush(window);
            Assert.Equal("14", selector.Content);
            Assert.Same(minute, Editor(picker));
            Assert.Equal("６７", minute.Text);
            Assert.False(picker.IsInputValid);
            minute.SelectAll();
            minute.SelectedText = "04";
            Flush(window);
            Assert.True(picker.IsInputValid);
            Assert.Equal(new TimeOnly(14, 4), picker.SelectedTime);
        }
        finally { window.Close(); }
    }

    private static TextBox Editor(TimeInput picker) =>
        picker.GetVisualDescendants().OfType<TextBox>().Single(field => field.IsEffectivelyVisible);

    private static void Flush(Window window) { Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
}
