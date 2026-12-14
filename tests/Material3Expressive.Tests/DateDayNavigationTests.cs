using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Xunit;
using DatePicker = Material3Expressive.Components.DatePicker;

namespace Material3Expressive.Tests;

public class DateDayNavigationTests
{
    [AvaloniaTheory]
    [InlineData(false, false)] [InlineData(false, true)]
    [InlineData(true, false)] [InlineData(true, true)]
    public void EnterCommitsTheNearestEnabledDayAndTheHeaderShowsItsEntireMonth(bool previous, bool rtl)
    {
        var destination = previous ? new DateOnly(2023, 12, 31) : new DateOnly(2024, 4, 1);
        using var view = new CalendarView(previous, rtl, date => date.Year != 2024 || date.Month != (previous ? 1 : 3));
        view.Advance(70);
        Assert.Equal(destination, (view.Focused as Button)?.Tag);
        Assert.Equal(new DateOnly(destination.Year, destination.Month, 1), view.Picker.DisplayedMonth);
        Assert.Equal(0, view.Strip.ScrollOffset);
        Assert.Null(view.Picker.SelectedDate);
        view.Press(Key.Enter);
        Assert.Equal(destination, view.Picker.SelectedDate);
    }

    [AvaloniaTheory]
    [InlineData(false)] [InlineData(true)]
    public void ANewFocusRequestWinsEvenIfTheOldMonthFinishesMoving(bool previous)
    {
        using var view = new CalendarView(previous, false, _ => true);
        view.Advance(4);
        Assert.True(view.Strip.IsScrollInProgress);
        Assert.True(view.After.Focus(NavigationMethod.Tab));
        view.Advance(70);
        Assert.Same(view.After, view.Focused);
        view.Press(Key.Enter);
        Assert.Null(view.Picker.SelectedDate);
    }

    [AvaloniaTheory]
    [InlineData(false)] [InlineData(true)]
    public void NoRemainingDatesMovesOutInTheSameDirection(bool previous)
    {
        using var view = new CalendarView(previous, false, date => date is { Year: 2024, Month: 2 });
        view.Advance(70);
        var next = view.Picker.GetVisualDescendants().OfType<Button>()
            .Single(b => AutomationProperties.GetName(b) == "Change to next month");
        Assert.Same(previous ? next : view.After, view.Focused);
        Assert.Null(view.Picker.SelectedDate);
    }

    // date-keyboard.day-next-two and day-next-gap measure the two-item
    // beyond-bounds limit after first moving to March.
    [AvaloniaTheory]
    [InlineData(5)] [InlineData(6)]
    public void MonthSearchStopsAfterTwoExtraPages(int availableMonth)
    {
        var latest = DateOnly.MinValue;
        var destination = new DateOnly(2024, availableMonth, 4);
        using var view = new CalendarView(false, false, date =>
        {
            if (date > latest) latest = date;
            return date is { Year: 2024, Month: 2 } || date >= destination;
        });
        view.Advance(70);
        if (availableMonth == 5) Assert.Equal(destination, (view.Focused as Button)?.Tag);
        else Assert.Same(view.After, view.Focused);
        Assert.Equal(new DateOnly(2024, 5, 31), latest);
        Assert.Single(view.Strip.Children);
    }

    [AvaloniaFact]
    public void ADisabledYearIsNotProbedForIndividualDays()
    {
        var rejectedYearCalls = 0;
        using var view = new CalendarView(true, false, date =>
        {
            if (date.Year == 2023) rejectedYearCalls++;
            return date.Month == 2;
        }, year => year != 2023);
        view.Advance(70);
        Assert.Equal(0, rejectedYearCalls);
        Assert.Equal("Change to next month", AutomationProperties.GetName(Assert.IsAssignableFrom<Button>(view.Focused)));
    }

    [AvaloniaFact]
    public void CrossingIntoAnEnabledMonthUsesRealizedButtonsInsteadOfCallingThePredicateAgain()
    {
        var march = new List<int>();
        using var view = new CalendarView(false, false, date =>
        {
            if (date.Month != 3) return true;
            march.Add(date.Day);
            return date.Day >= 4;
        });
        view.Advance(70);
        Assert.Equal(new DateOnly(2024, 3, 4), (view.Focused as Button)?.Tag);
        Assert.Equal(Enumerable.Range(1, 31), march);
    }

    [AvaloniaFact]
    public void EvenAJumpToTheSameDestinationCancelsTheOldFocusRequest()
    {
        using var view = new CalendarView(false, false, _ => true);
        view.Advance(4);
        Assert.True(view.Strip.IsScrollInProgress);
        view.Strip.JumpToMonth(new(2024, 3, 1));
        view.Advance(70);
        Assert.False(view.Strip.IsKeyboardFocusWithin);
        Assert.Equal(new DateOnly(2024, 3, 1), view.Picker.DisplayedMonth);
    }

    private sealed class CalendarView : IDisposable
    {
        private readonly MotionTestClockScope _clock = new();
        private readonly MotionTestWindow _window;
        internal DatePicker Picker { get; }
        internal Button After { get; } = new() { Content = "After" };
        internal DateMonthStrip Strip { get; }
        internal IInputElement? Focused => _window.FocusManager!.GetFocusedElement();

        internal CalendarView(bool previous, bool rtl, Func<DateOnly, bool> selectable, Func<int, bool>? year = null)
        {
            Picker = new DatePicker
            {
                MinYear = 2023, MaxYear = 2026, IsYearSelectable = year, DisplayedMonth = new(2024, 2, 1),
                Culture = CultureInfo.GetCultureInfo("en-US"), IsDateSelectable = selectable,
                FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight
            };
            _window = DialogTests.Show(new StackPanel { Children = { Picker, After } }, 700);
            Strip = Picker.GetVisualDescendants().OfType<DateMonthStrip>().Single();
            var start = new DateOnly(2024, 2, previous ? 1 : 29);
            Assert.True(Strip.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Tag, start)).Focus(NavigationMethod.Tab));
            Press(previous != rtl ? Key.Left : Key.Right);
        }

        internal void Press(Key key)
        {
            _window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
            _window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);
            Flush();
        }

        internal void Advance(int frames)
        {
            for (var i = 0; i < frames; i++) { _clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(); }
        }

        private void Flush() { Dispatcher.UIThread.RunJobs(); _window.UpdateLayout(); Dispatcher.UIThread.RunJobs(); }
        public void Dispose() { _window.Close(); _clock.Dispose(); }
    }
}
