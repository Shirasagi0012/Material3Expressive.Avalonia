using System.Globalization;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Xunit;
using DatePicker = Material3Expressive.Components.DatePicker;

namespace Material3Expressive.Tests;

public class DateInputEditingTests
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");
    private static readonly DateOnly LeapDay = new(2024, 2, 29);

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ProgrammaticSelectionCanBeUnavailableWithoutTheEditorWritingItBack(bool shared)
    {
        using var clock = new MotionTestClockScope();
        var picker = new DatePicker {
            Culture = English, DisplayMode = DatePickerDisplayMode.Input, AutoFocusInput = false,
            SelectedDate = LeapDay, IsDateSelectable = _ => false
        };
        if (shared) picker.State = new(LeapDay, LeapDay, displayMode: DatePickerDisplayMode.Input, culture: English)
            { IsDateSelectable = _ => false };
        var window = DialogTests.Show(picker);
        try
        {
            var field = picker.GetVisualDescendants().OfType<TextBox>().Single();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(LeapDay, picker.SelectedDate);
            Assert.True(MaterialTextField.GetIsError(field));
            Assert.Equal("02/29/2024", field.Text);
            picker.SelectedDate = LeapDay.AddDays(1);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(LeapDay.AddDays(1), picker.SelectedDate);
            if (shared) Assert.Equal(picker.SelectedDate, picker.State!.SelectedDate);
            Assert.Equal("03/01/2024", field.Text);
            Assert.True(MaterialTextField.GetIsError(field));
            picker.SelectedDate = null;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("", field.Text);
            Assert.False(MaterialTextField.GetIsError(field));
            Assert.Equal("", MaterialTextField.GetErrorMessage(field));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void PublishingOneEndpointPreservesAnotherDraftSelectionAndFocus(bool shared)
    {
        using var clock = new MotionTestClockScope();
        var picker = new DateRangePicker {
            DisplayMode = DatePickerDisplayMode.Input, Culture = English,
            SelectedRange = new(LeapDay, null), AutoFocusInput = false
        };
        if (shared) picker.State = new(new(LeapDay, null), LeapDay, displayMode: DatePickerDisplayMode.Input, culture: English);
        var window = DialogTests.Show(picker);
        try
        {
            Dispatcher.UIThread.RunJobs();
            var fields = picker.GetVisualDescendants().OfType<TextBox>().ToArray();
            var end = fields[1];
            end.Focus();
            end.Text = "031";
            Dispatcher.UIThread.RunJobs();
            end.SelectionStart = 1;
            end.SelectionEnd = 3;
            picker.SelectedRange = new(LeapDay.AddDays(-1), null);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("02/28/2024", fields[0].Text);
            Assert.Equal("03/1", end.Text);
            Assert.True(end.IsFocused);
            Assert.Equal((1, 3), (end.SelectionStart, end.SelectionEnd));

            picker.SelectedRange = new(LeapDay.AddDays(-1), LeapDay.AddDays(5));
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("03/05/2024", end.Text);
            Assert.Equal(end.Text.Length, end.CaretIndex);
            fields[0].Focus();
            fields[0].SelectionStart = 6;
            fields[0].SelectionEnd = 10;
            picker.SelectedRange = new(LeapDay.AddDays(-1), null);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("", end.Text);
            Assert.Equal((6, 10), (fields[0].SelectionStart, fields[0].SelectionEnd));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void CalendarNavigationAndRuleChangesRevalidateWithoutReplacingTheEditor(bool shared)
    {
        using var clock = new MotionTestClockScope();
        var picker = new DatePicker {
            DisplayMode = DatePickerDisplayMode.Input, Culture = English, AutoFocusInput = false
        };
        if (shared) picker.State = new(null, LeapDay, displayMode: DatePickerDisplayMode.Input, culture: English);
        var window = DialogTests.Show(picker);
        try
        {
            var field = picker.GetVisualDescendants().OfType<TextBox>().Single();
            field.Focus();
            field.Text = "022";
            Dispatcher.UIThread.RunJobs();
            field.SelectionStart = 1;
            field.SelectionEnd = 3;
            picker.DisplayedMonth = LeapDay.AddMonths(1);
            picker.IsYearSelectable = year => year != 2024;
            Dispatcher.UIThread.RunJobs();
            Assert.Same(field, picker.GetVisualDescendants().OfType<TextBox>().Single());
            Assert.Equal("02/2", field.Text);
            Assert.True(field.IsFocused);
            Assert.Equal((1, 3), (field.SelectionStart, field.SelectionEnd));
            // The fixed Core revalidates nonempty partial drafts in rememberSaveable(text).
            Assert.True(MaterialTextField.GetIsError(field));
            Assert.Contains("MM/DD/YYYY", MaterialTextField.GetErrorMessage(field));

            field.Text = "02292024";
            Dispatcher.UIThread.RunJobs();
            Assert.True(MaterialTextField.GetIsError(field));
            Assert.Null(picker.SelectedDate);
            picker.IsYearSelectable = null;
            Assert.False(MaterialTextField.GetIsError(field));
            Assert.Null(picker.SelectedDate);
            picker.IsDateSelectable = d => d != LeapDay;
            Assert.True(MaterialTextField.GetIsError(field));
            Assert.Equal("02/29/2024", field.Text);
            Assert.True(field.IsFocused);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ANewSelectionDuringValidationWinsOverBothTheEditAndItsError(bool replaceState)
    {
        using var clock = new MotionTestClockScope();
        var picker = new DatePicker {
            DisplayMode = DatePickerDisplayMode.Input, Culture = English, AutoFocusInput = false
        };
        var next = LeapDay.AddDays(1);
        picker.IsDateSelectable = date =>
        {
            if (date != LeapDay) return true;
            if (replaceState)
                picker.State = new(next, next, displayMode: DatePickerDisplayMode.Input, culture: English);
            else picker.SelectedDate = next;
            return false;
        };
        var window = DialogTests.Show(picker);
        try
        {
            var field = picker.GetVisualDescendants().OfType<TextBox>().Single();
            field.Text = "02292024";
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var active = picker.GetVisualDescendants().OfType<TextBox>().Single();
            Assert.Equal(next, picker.SelectedDate);
            Assert.Equal("03/01/2024", active.Text);
            Assert.False(MaterialTextField.GetIsError(active));
            Assert.Equal("", MaterialTextField.GetErrorMessage(active));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ImmediateModeSwitchIncludesTheLastAcceptedAutomationEdit()
    {
        using var clock = new MotionTestClockScope();
        var state = new DatePickerState(null, LeapDay, displayMode: DatePickerDisplayMode.Input, culture: English);
        var picker = new DatePicker { State = state, AutoFocusInput = false };
        var window = DialogTests.Show(picker);
        try
        {
            var field = picker.GetVisualDescendants().OfType<TextBox>().Single();
            var provider = Assert.IsAssignableFrom<IValueProvider>(ControlAutomationPeer.CreatePeerForElement(field));
            provider.SetValue("03012024");
            state.DisplayMode = DatePickerDisplayMode.Picker;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(LeapDay.AddDays(1), state.SelectedDate);
            Assert.Equal(LeapDay.AddDays(1), state.DisplayedMonth);
            provider.SetValue("01022025");
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(LeapDay.AddDays(1), picker.SelectedDate);
        }
        finally { window.Close(); }
    }
}
