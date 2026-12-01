using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Styles;
using SkiaSharp;
using Xunit;
using Calendar = Avalonia.Controls.Calendar;

namespace Material3Expressive.Tests;

public sealed class NativeCalendarThemeTests
{
    [AvaloniaFact]
    public void MaterialOnly_StandalonePrimitivesUseTheirOwnImplicitThemes()
    {
        var item = new CalendarItem();
        var month = new CalendarButton { Content = "Feb" };
        var day = new CalendarDayButton { Content = "29" };
        var window = Show(new StackPanel { Children = { item, month, day } });
        try
        {
            AssertImplicitTheme(item, "MaterialNativeCalendarItemTheme");
            AssertImplicitTheme(month, "MaterialNativeCalendarYearTheme");
            AssertImplicitTheme(day, "MaterialNativeCalendarDayTheme");
            Assert.Equal(42, item.GetVisualDescendants().OfType<CalendarDayButton>().Count());
            Assert.Equal("Feb", Presenter(month).Content);
            Assert.Equal("29", Presenter(day).Content);
            Assert.True(month.Bounds.Height > 0);
            Assert.True(day.Bounds.Height > 0);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData(false, "en-US")]
    [InlineData(true, "en-US")]
    [InlineData(false, "fr-FR")]
    [InlineData(true, "fr-FR")]
    [InlineData(false, "ar-SA")]
    [InlineData(true, "ar-SA")]
    public void Calendar_NativeModesAndInputFollowFluent(bool fluent, string cultureName)
    {
        var previousCulture = CultureInfo.CurrentCulture;
        var culture = CultureInfo.GetCultureInfo(cultureName);
        CultureInfo.CurrentCulture = culture;
        var date = new DateTime(2024, 2, 10);
        var rtl = culture.TextInfo.IsRightToLeft;
        var calendar = new Calendar
        {
            DisplayDate = date,
            FirstDayOfWeek = DayOfWeek.Monday,
            FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
        };
        var modes = new List<CalendarMode>();
        calendar.DisplayModeChanged += (_, _) => modes.Add(calendar.DisplayMode);
        var changes = new List<DateTime>();
        calendar.SelectedDatesChanged += (_, e) => changes.AddRange(e.AddedItems.Cast<DateTime>());
        var window = Show(calendar, fluent);
        try
        {
            var item = Part<CalendarItem>(calendar, "PART_CalendarItem");
            var monthGrid = Part<Grid>(item, "PART_MonthView");
            var yearGrid = Part<Grid>(item, "PART_YearView");
            var header = Part<Button>(item, "PART_HeaderButton");
            var firstTitle = Assert.IsType<TextBlock>(monthGrid.Children[0]);

            // Avalonia's native Calendar uses the culture's Gregorian date format.
            var gregorian = (CultureInfo)culture.Clone();
            gregorian.DateTimeFormat.Calendar = Assert.Single(culture.OptionalCalendars.OfType<GregorianCalendar>());
            Assert.Equal(date.ToString("Y", gregorian), header.Content);
            Assert.Equal(gregorian.DateTimeFormat.ShortestDayNames[(int)DayOfWeek.Monday], firstTitle.Text);
            Assert.Equal(rtl, Center(Day(calendar, date), window).X > Center(Day(calendar, date.AddDays(1)), window).X);

            Click(window, Part<Button>(item, "PART_NextButton"));
            Assert.Equal(3, calendar.DisplayDate.Month);
            Click(window, Part<Button>(item, "PART_PreviousButton"));
            Assert.Equal(2, calendar.DisplayDate.Month);

            Click(window, Day(calendar, date));
            Assert.Equal(date, calendar.SelectedDate);
            Press(window, Key.Right);
            // Avalonia 12.1.5 treats Right as chronological next even in RTL.
            Assert.Equal(date.AddDays(1), calendar.SelectedDate);
            Assert.Equal(new[] { date, date.AddDays(1) }, changes);

            Click(window, header);
            Assert.Equal(CalendarMode.Year, calendar.DisplayMode);
            Assert.False(monthGrid.IsEffectivelyVisible);
            Assert.True(yearGrid.IsEffectivelyVisible);
            Assert.Contains(":selected", Period(calendar, date.Year, date.Month).Classes);
            Assert.Equal(gregorian.DateTimeFormat.AbbreviatedMonthNames[1], Period(calendar, date.Year, date.Month).Content);
            Click(window, header);
            Assert.Equal(CalendarMode.Decade, calendar.DisplayMode);
            Assert.False(header.IsEnabled);
            Assert.Contains("2020", Assert.IsType<string>(header.Content));
            Assert.Contains(":inactive", Period(calendar, 2019, 1).Classes);
            Click(window, Part<Button>(item, "PART_NextButton"));
            Assert.Contains("2030", Assert.IsType<string>(header.Content));
            Click(window, Part<Button>(item, "PART_PreviousButton"));

            Click(window, Period(calendar, 2025, 1));
            Assert.Equal(CalendarMode.Year, calendar.DisplayMode);
            Click(window, Period(calendar, 2025, 4));
            Assert.Equal(CalendarMode.Month, calendar.DisplayMode);
            Assert.True(monthGrid.IsEffectivelyVisible);
            Assert.False(yearGrid.IsEffectivelyVisible);
            Assert.Equal(new DateTime(2025, 4, 1), calendar.DisplayDate);
            Assert.Equal(date.AddDays(1), calendar.SelectedDate);
            Assert.Equal(new[] { CalendarMode.Year, CalendarMode.Decade, CalendarMode.Year, CalendarMode.Month }, modes);
        }
        finally
        {
            window.Close();
            CultureInfo.CurrentCulture = previousCulture;
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Calendar_NativeRangesAndBlackoutDatesFollowFluent(bool fluent)
    {
        var first = new DateTime(2024, 2, 5);
        var calendar = new Calendar
        {
            DisplayDate = first,
            SelectionMode = CalendarSelectionMode.SingleRange,
        };
        var blackout = first.AddDays(4);
        calendar.BlackoutDates.Add(new CalendarDateRange(blackout));
        var window = Show(calendar, fluent);
        try
        {
            Click(window, Day(calendar, first));
            Click(window, Day(calendar, first.AddDays(2)));
            Assert.Equal(new[] { first, first.AddDays(1), first.AddDays(2) }, calendar.SelectedDates);
            Assert.Contains(":selected", Day(calendar, first.AddDays(1)).Classes);

            calendar.SelectionMode = CalendarSelectionMode.MultipleRange;
            calendar.AllowTapRangeSelection = false;
            Click(window, Day(calendar, first));
            Click(window, Day(calendar, first.AddDays(2)), RawInputModifiers.Shift);
            var second = first.AddDays(7);
            Click(window, Day(calendar, second), RawInputModifiers.Control);
            var expected = new[] { first, first.AddDays(1), first.AddDays(2), second };
            Assert.Equal(expected, calendar.SelectedDates.Order());

            Click(window, Day(calendar, blackout), RawInputModifiers.Control);
            Assert.Equal(expected, calendar.SelectedDates.Order());

            calendar.IsEnabled = false;
            Layout(window);
            Assert.False(Day(calendar, second).IsEffectivelyEnabled);
            Click(window, Day(calendar, first), RawInputModifiers.Control);
            Assert.Equal(expected, calendar.SelectedDates.Order());
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void MaterialOnly_DayAndPeriodStatesRespectNativeVisibilityAndThemeVariants()
    {
        var today = DateTime.Today;
        var firstOfMonth = new DateTime(today.Year, today.Month, 1);
        var start = firstOfMonth.AddDays(-1);
        var blackout = today.Day == 1 ? today.AddDays(1) : firstOfMonth;
        var calendar = new Calendar
        {
            DisplayDate = today,
            DisplayDateStart = start,
            FirstDayOfWeek = firstOfMonth.DayOfWeek,
        };
        calendar.BlackoutDates.Add(new CalendarDateRange(blackout));
        var window = Show(calendar);
        try
        {
            AssertImplicitTheme(calendar, "MaterialNativeCalendarTheme");
            var item = Part<CalendarItem>(calendar, "PART_CalendarItem");
            AssertImplicitTheme(item, "MaterialNativeCalendarItemTheme");
            var current = Day(calendar, today);
            AssertImplicitTheme(current, "MaterialNativeCalendarDayTheme");
            Assert.Contains(":today", current.Classes);
            Assert.Equal(new Thickness(1), current.BorderThickness);
            Assert.Equal(0.38, Presenter(Day(calendar, start)).Opacity);
            Assert.Contains(":blackout", Day(calendar, blackout).Classes);
            Assert.Equal(0.38, Presenter(Day(calendar, blackout)).Opacity);
            Assert.Equal(0, Day(calendar, start.AddDays(-1)).Opacity);
            Assert.False(Day(calendar, start.AddDays(-1)).IsEnabled);

            Click(window, current);
            Assert.Contains(":selected", current.Classes);
            var light = SelectedPixel(window, current);
            window.RequestedThemeVariant = ThemeVariant.Dark;
            Assert.NotEqual(light, SelectedPixel(window, current));

            calendar.IsTodayHighlighted = false;
            Assert.DoesNotContain(":today", current.Classes);
            calendar.IsEnabled = false;
            Assert.Equal(0.38, Part<Grid>(item, "PART_MonthView").Opacity);
            calendar.IsEnabled = true;
            calendar.DisplayDateStart = null;
            Click(window, Part<Button>(item, "PART_HeaderButton"));
            Click(window, Part<Button>(item, "PART_HeaderButton"));
            var previousDecade = Period(calendar, today.Year / 10 * 10 - 1, 1);
            AssertImplicitTheme(previousDecade, "MaterialNativeCalendarYearTheme");
            Assert.Contains(":inactive", previousDecade.Classes);
            Assert.Equal(0.38, Presenter(previousDecade).Opacity);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Calendar_UsesScopedThemesThroughStandaloneAndPopupTemplates(bool popup)
    {
        var date = new DateTime(2024, 2, 10);
        var calendar = new Calendar { DisplayDate = date };
        var picker = new CalendarDatePicker { DisplayDate = date, SelectedDate = date };
        var scope = new StackPanel { Children = { popup ? picker : calendar } };
        var material = new MaterialTheme();
        foreach (var (type, key) in new[]
        {
            (typeof(Calendar), "MaterialNativeCalendarTheme"),
            (typeof(CalendarItem), "MaterialNativeCalendarItemTheme"),
            (typeof(CalendarDayButton), "MaterialNativeCalendarDayTheme"),
            (typeof(CalendarButton), "MaterialNativeCalendarYearTheme"),
        })
        {
            Assert.True(material.TryGetResource(key, ThemeVariant.Light, out var resource));
            var theme = new ControlTheme(type) { BasedOn = Assert.IsType<ControlTheme>(resource) };
            theme.Setters.Add(new Setter(Control.TagProperty, type));
            scope.Resources[type] = theme;
        }

        var window = Show(scope, material: material);
        try
        {
            if (popup)
            {
                OpenPicker(window, picker);
                calendar = Assert.IsType<Calendar>(Part<Popup>(picker, "PART_Popup").Child);
            }
            var item = Part<CalendarItem>(calendar, "PART_CalendarItem");
            Assert.Equal(typeof(Calendar), calendar.Tag);
            Assert.Equal(typeof(CalendarItem), item.Tag);
            Assert.Equal(typeof(CalendarDayButton), Day(calendar, date).Tag);
            Click(window, Part<Button>(item, "PART_HeaderButton"));
            Assert.Equal(typeof(CalendarButton), Period(calendar, date.Year, date.Month).Tag);
            calendar.DisplayMode = CalendarMode.Month;
            Layout(window);

            var picked = date.AddDays(1);
            var day = Day(calendar, picked);
            var explicitTheme = new ControlTheme(typeof(CalendarDayButton))
            {
                BasedOn = Assert.IsType<ControlTheme>(scope.Resources[typeof(CalendarDayButton)]),
            };
            explicitTheme.Setters.Add(new Setter(Control.TagProperty, "Explicit"));
            day.Theme = explicitTheme;
            Layout(window);
            Assert.Equal("Explicit", day.Tag);
            Click(window, day);
            Assert.Equal(picked, calendar.SelectedDate);
            if (popup)
            {
                Assert.Equal(picked, picker.SelectedDate);
                Assert.False(picker.IsDropDownOpen);
            }
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void MaterialOnly_CalendarDatePickerOpensSelectsAndReopensWithTheImplicitCalendar()
    {
        var date = new DateTime(2024, 2, 10);
        var picker = new CalendarDatePicker { DisplayDate = date, SelectedDate = date };
        var window = Show(picker);
        try
        {
            Assert.NotNull(picker.BlackoutDates);
            picker.BlackoutDates.Add(new CalendarDateRange(date.AddDays(1)));
            OpenPicker(window, picker);
            var popup = Part<Popup>(picker, "PART_Popup");
            Assert.True(popup.IsOpen);
            var calendar = Assert.IsType<Calendar>(popup.Child);
            AssertImplicitTheme(calendar, "MaterialNativeCalendarTheme");
            Assert.Contains(":selected", Day(calendar, date).Classes);

            Click(window, Day(calendar, date.AddDays(1)));
            Assert.True(popup.IsOpen);
            Assert.Equal(date, picker.SelectedDate);
            var picked = date.AddDays(2);
            Click(window, Day(calendar, picked));
            Assert.Equal(picked, picker.SelectedDate);
            Assert.False(popup.IsOpen);
            Assert.Equal(picker.Text, Part<TextBox>(picker, "PART_TextBox").Text);

            OpenPicker(window, picker);
            Assert.Contains(":selected", Day(calendar, picked).Classes);
            Press(window, Key.Escape);
            Assert.False(popup.IsOpen);
            Assert.Equal(picked, picker.SelectedDate);
        }
        finally
        {
            window.Close();
        }
    }

    private static void OpenPicker(Window window, CalendarDatePicker picker)
    {
        var button = picker.GetVisualDescendants().OfType<Button>()
            .Single(control => AutomationProperties.GetName(control) == "Choose date");
        Click(window, button);
        Assert.True(picker.IsDropDownOpen);
    }

    private static void AssertImplicitTheme(TemplatedControl control, string name)
    {
        Assert.Equal(control.GetType(), control.StyleKey);
        Assert.Null(control.Theme);
        Assert.NotNull(control.Template);
        var theme = Assert.IsType<ControlTheme>(control.FindResource(control.StyleKey));
        Assert.Same(control.FindResource(name), theme.BasedOn);
    }

    private static CalendarDayButton Day(Calendar calendar, DateTime date) =>
        Assert.Single(calendar.GetVisualDescendants().OfType<CalendarDayButton>(), b => Equals(date, b.DataContext));

    private static CalendarButton Period(Calendar calendar, int year, int month) =>
        Assert.Single(calendar.GetVisualDescendants().OfType<CalendarButton>(),
            b => b.DataContext is DateTime date && date.Year == year && date.Month == month && b.IsEffectivelyVisible);

    private static T Part<T>(Control root, string name) where T : Control =>
        Assert.Single(root.GetVisualDescendants().OfType<T>(), control => control.Name == name);

    private static ContentPresenter Presenter(TemplatedControl button) =>
        Part<ContentPresenter>(button, "PART_ContentPresenter");

    private static SKColor SelectedPixel(Window window, CalendarDayButton day)
    {
        Layout(window);
        var color = Assert.IsAssignableFrom<ISolidColorBrush>(day.Background).Color;
        using var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        using var stream = new MemoryStream();
        frame.Save(stream, PngBitmapEncoderOptions.Default);
        stream.Position = 0;
        using var bitmap = SKBitmap.Decode(stream);
        var point = day.TranslatePoint(new Point(8, day.Bounds.Height / 2), window)!.Value;
        var pixel = bitmap.GetPixel((int)point.X, (int)point.Y);
        Assert.Equal(new SKColor(color.R, color.G, color.B, color.A), pixel);
        return pixel;
    }

    private static Point Center(Control control, Window window) =>
        control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;

    private static void Click(Window window, Control control, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        Assert.True(control.IsEffectivelyVisible);
        var point = Center(control, window);
        window.MouseMove(point);
        window.MouseDown(point, MouseButton.Left, modifiers);
        window.MouseUp(point, MouseButton.Left, modifiers);
        Layout(window);
    }

    private static void Press(Window window, Key key)
    {
        var physicalKey = key == Key.Right ? PhysicalKey.ArrowRight : PhysicalKey.Escape;
        window.KeyPress(key, RawInputModifiers.None, physicalKey, null);
        window.KeyRelease(key, RawInputModifiers.None, physicalKey, null);
        Layout(window);
    }

    private static void Layout(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }

    private static Window Show(Control content, bool fluent = false, MaterialTheme? material = null)
    {
        var window = new MotionTestWindow { Width = 640, Height = 640, RequestedThemeVariant = ThemeVariant.Light };
        window.Styles.Add(fluent ? new FluentTheme() : material ?? new MaterialTheme());
        window.Content = content;
        window.Show();
        Layout(window);
        return window;
    }
}
