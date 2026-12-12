using System.Globalization;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Xunit;
using DatePicker = Material3Expressive.Components.DatePicker;

namespace Material3Expressive.Tests;

public class DatePickerStateTests
{
    private static readonly DateOnly LeapDay = new(2024, 2, 29);
    private static readonly DateOnly May = new(2024, 5, 1);

    [AvaloniaTheory]
    [InlineData(DatePickerDisplayMode.Picker)]
    [InlineData(DatePickerDisplayMode.Input)]
    public void QueuedEditFromPreviousStateCannotChangeReplacementState(DatePickerDisplayMode mode)
    {
        var culture = CultureInfo.GetCultureInfo("en-US");
        var picker = new DatePicker { State = new(LeapDay, LeapDay, displayMode: DatePickerDisplayMode.Input, culture: culture) };
        var window = DialogTests.Show(picker, 560);
        try
        {
            Dispatcher.UIThread.RunJobs();
            var field = picker.GetVisualDescendants().OfType<TextBox>().Single(b => b.Name == "PART_DateInput");
            field.Focus();
            var provider = Assert.IsAssignableFrom<IValueProvider>(ControlAutomationPeer.CreatePeerForElement(field));
            provider.SetValue("03042024");
            Assert.Equal("03/04/2024", field.Text);
            var replacement = new DatePickerState(May, May, displayMode: mode, culture: culture);
            var selections = new List<DateOnly?>();
            replacement.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(replacement.SelectedDate)) selections.Add(replacement.SelectedDate);
            };
            picker.State = replacement;
            Dispatcher.UIThread.RunJobs();
            Assert.Empty(selections);
            Assert.Equal(May, replacement.SelectedDate);
            Assert.Equal(May, picker.SelectedDate);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void QueuedRangeEndEditCannotPublishIntoANewRange()
    {
        var culture = CultureInfo.GetCultureInfo("en-US");
        var picker = new DateRangePicker { State = new(new(LeapDay, null), LeapDay,
            displayMode: DatePickerDisplayMode.Input, culture: culture) };
        var window = DialogTests.Show(picker, 560);
        try
        {
            Dispatcher.UIThread.RunJobs();
            var end = picker.GetVisualDescendants().OfType<TextBox>().Single(b => b.Name == "PART_EndInput");
            var provider = Assert.IsAssignableFrom<IValueProvider>(ControlAutomationPeer.CreatePeerForElement(end));
            provider.SetValue("05202024");
            var replacement = new DateRangePickerState(new(May, May.AddDays(1)), May, culture: culture);
            picker.State = replacement;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(new DateRange(May, May.AddDays(1)), replacement.SelectedRange);
        }
        finally { window.Close(); }
    }

    [Fact]
    public void StateCanonicalizesMonthAndNavigatesOnModeWritesOnly()
    {
        var state = new DatePickerState(LeapDay, May.AddDays(12), 2023, 2025);
        Assert.Equal(May, state.DisplayedMonth);
        state.DisplayedMonth = new DateOnly(2026, 6, 1);
        Assert.Equal(May, state.DisplayedMonth);
        state.SelectedDate = new DateOnly(2025, 12, 31);
        Assert.Equal(May, state.DisplayedMonth);
        state.DisplayMode = DatePickerDisplayMode.Picker;
        Assert.Equal(new DateOnly(2025, 12, 1), state.DisplayedMonth);
        state.SelectedDate = new DateOnly(2026, 1, 1);
        Assert.Null(state.SelectedDate);
        state.DisplayMode = DatePickerDisplayMode.Input;
        Assert.Equal(new DateOnly(2025, 12, 1), state.DisplayedMonth);
        Assert.Equal(new DateOnly(2024, 2, 1), new DatePickerState(LeapDay).DisplayedMonth);
        var today = DateOnly.FromDateTime(DateTime.Today);
        Assert.Equal(new DateOnly(today.Year, today.Month, 1), new DatePickerState(LeapDay, null).DisplayedMonth);
    }

    [Fact]
    public void RangeNormalizesEndpointsBeforeCheckingOrderAndSavesPartialSelection()
    {
        var state = new DateRangePickerState(new(LeapDay, LeapDay.AddDays(1)), May, 2024, 2025);
        state.SelectedRange = new(LeapDay, new DateOnly(2026, 1, 1));
        Assert.Equal(new DateRange(LeapDay, null), state.SelectedRange);
        var saved = JsonSerializer.Deserialize<DateRangePickerSavedState>(JsonSerializer.Serialize(state.Save()));
        var restored = DateRangePickerState.Restore(saved, CultureInfo.GetCultureInfo("fr-FR"));
        Assert.Equal(state.Save(), restored.Save());
        Assert.Equal("fr-FR", restored.Culture.Name);
        restored.SelectedRange = new(LeapDay, LeapDay.AddDays(-1));
        Assert.Equal(default, restored.SelectedRange);
        restored.SelectedRange = new(null, LeapDay);
        Assert.Equal(default, restored.SelectedRange);
        restored.SelectedRange = new(LeapDay, LeapDay);
        Assert.Equal(new DateRange(LeapDay, LeapDay), restored.SelectedRange);
    }

    [AvaloniaFact]
    public void DirectRangeBindingAndSharedStateNormalizeTheSameEndpoints()
    {
        var picker = new DateRangePicker { MinYear = 2024, MaxYear = 2025, DisplayedMonth = May };
        var state = new DateRangePickerState(default, May, 2024, 2025);
        var window = DialogTests.Show(picker);
        try
        {
            Check(new(LeapDay, LeapDay), new(LeapDay, LeapDay));
            Check(new(LeapDay, new DateOnly(2023, 12, 31)), new(LeapDay, null));
            Check(new(LeapDay, LeapDay.AddDays(-1)), default);
            Check(new(LeapDay, May), new(LeapDay, May));
            Check(new(new DateOnly(2023, 12, 31), May), default);
            Check(new(null, May), default);
        }
        finally { window.Close(); }

        void Check(DateRange requested, DateRange expected)
        {
            picker.SelectedRange = requested;
            state.SelectedRange = requested;
            Assert.Equal(expected, picker.SelectedRange);
            Assert.Equal(expected, state.SelectedRange);
        }
    }

    [AvaloniaFact]
    public void TwoPickersObserveCalendarSelectionNavigationModeAndReplacement()
    {
        using var clock = new MotionTestClockScope();
        var state = new DatePickerState(LeapDay, May, 2023, 2025, culture: CultureInfo.GetCultureInfo("en-US"));
        var first = new DatePicker { State = state };
        var second = new DatePicker { State = state };
        var controls = new Grid { Children = { first, second } };
        var window = DialogTests.Show(controls);
        try
        {
            var initialBody = first.GetVisualDescendants().OfType<DateEntryContent>().Single();
            Assert.Equal(1, initialBody.VisibleSlotCount);
            Assert.Equal(initialBody.TargetScope!.Transition.TargetState, initialBody.TargetScope.Transition.CurrentState);
            first.Controller.Select(May.AddDays(2));
            Assert.Equal(May.AddDays(2), state.SelectedDate);
            Assert.Equal(state.SelectedDate, second.SelectedDate);
            first.DisplayedMonth = May.AddMonths(1).AddDays(3);
            Assert.Equal(May.AddMonths(1), second.DisplayedMonth);
            Assert.Equal(second.DisplayedMonth, first.DisplayedMonth);
            first.DisplayMode = DatePickerDisplayMode.Input;
            Assert.Equal(DatePickerDisplayMode.Input, second.DisplayMode);
            Assert.Equal(May, state.DisplayedMonth);
            Assert.Equal(May, first.DisplayedMonth);
            state.IsDateSelectable = date => date != LeapDay;
            first.Controller.Select(LeapDay);
            Assert.Equal(May.AddDays(2), state.SelectedDate);
            // Programmatic selection, unlike calendar activation, only validates the year range.
            second.SelectedDate = LeapDay;
            Assert.Equal(LeapDay, first.SelectedDate);
            var saved = JsonSerializer.Deserialize<DatePickerSavedState>(JsonSerializer.Serialize(state.Save()));
            var replacement = DatePickerState.Restore(saved, CultureInfo.GetCultureInfo("de-DE"));
            first.State = replacement;
            Assert.Equal("de-DE", first.Culture.Name);
            state.SelectedDate = null;
            Assert.Null(second.SelectedDate);
            Assert.Equal(LeapDay, first.SelectedDate);
            first.State = null;
            replacement.SelectedDate = null;
            Assert.Equal(LeapDay, first.SelectedDate);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void BrowsingSharedMonthInInputModePreservesLocalDraft()
    {
        using var clock = new MotionTestClockScope();
        var state = new DatePickerState(null, May, displayMode: DatePickerDisplayMode.Input,
            culture: CultureInfo.GetCultureInfo("en-US"));
        var picker = new DatePicker { State = state };
        var window = DialogTests.Show(picker);
        try
        {
            var editor = picker.GetVisualDescendants().OfType<TextBox>().Single();
            editor.Text = "022";
            var draft = editor.Text;
            state.DisplayedMonth = May.AddMonths(2);
            state.DisplayMode = DatePickerDisplayMode.Input;
            Assert.Same(editor, picker.GetVisualDescendants().OfType<TextBox>().Single());
            Assert.Equal(draft, editor.Text);
            Assert.Null(state.SelectedDate);
            Assert.Equal(May.AddMonths(2), picker.DisplayedMonth);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void SharedRangeSelectionRemainsAtomicAndRulesReachBothCalendars()
    {
        using var clock = new MotionTestClockScope();
        var state = new DateRangePickerState(default, May, 2024, 2025);
        var picker = new DateRangePicker { State = state, Height = 480 };
        var other = new DateRangePicker { State = state };
        var window = DialogTests.Show(picker);
        try
        {
            picker.Controller.Select(May);
            Assert.Equal(new DateRange(May, null), other.SelectedRange);
            picker.Controller.Select(May.AddDays(4));
            Assert.Equal(new DateRange(May, May.AddDays(4)), state.SelectedRange);
            other.IsYearSelectable = year => year != 2024;
            picker.Controller.Select(May.AddDays(2));
            Assert.Equal(new DateRange(May, May.AddDays(4)), picker.SelectedRange);
            other.DisplayedMonth = new DateOnly(2022, 2, 1);
            Assert.Equal(May, other.DisplayedMonth);
            state.SelectedRange = new(May.AddDays(3), May.AddDays(1));
            Assert.Equal(default, picker.SelectedRange);
            picker.SelectedRange = new(May, May.AddYears(4));
            Assert.Equal(new DateRange(May, null), other.SelectedRange);
            other.DisplayMode = DatePickerDisplayMode.Input;
            Assert.Equal(DatePickerDisplayMode.Input, picker.DisplayMode);
        }
        finally { window.Close(); }
    }
}
