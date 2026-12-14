using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Styles;
using Material3Expressive.Tokens;
using Xunit;
using DatePicker = Material3Expressive.Components.DatePicker;

namespace Material3Expressive.Tests;

public class DateDensityTokenTests
{
    [AvaloniaFact]
    public void GridDefinitionsFollowTokensIndependentlyOfButtonOverrides()
    {
        var picker = new DatePicker { MinYear = 2024, MaxYear = 2024 };
        var size = new MaterialTokenKey<double>("test.date-mode-size");
        picker.Resources[MaterialTokens.Comp.DatePickerModal.ModeToggleSize] = new TokenRef(size);
        picker.Resources[size] = 48d;
        var window = Show(picker);
        try
        {
            var toggle = picker.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "PART_ModeToggle");
            var modeAnchor = Assert.IsType<TooltipBox>(toggle.Parent);
            var style = new Style(selector => selector.OfType<IconButton>().Class("custom-mode")) {
                Setters = { new Setter(Layoutable.MinWidthProperty, 90d) }
            };
            toggle.Styles.Add(style);
            toggle.Classes.Add("custom-mode");
            Flush(window);
            Assert.Equal(90, toggle.MinWidth);
            Assert.Equal(48, modeAnchor.Width);
            toggle.MinWidth = 100;
            picker.Resources[size] = 60d;
            Flush(window);
            Assert.Equal(100, toggle.MinWidth);
            Assert.Equal(60, modeAnchor.Width);
            Assert.Equal(60, toggle.Height);

            var arrow = picker.GetVisualDescendants().OfType<IconButton>().First(b => b.Name != "PART_ModeToggle");
            var anchor = Assert.IsType<TooltipBox>(arrow.Parent);
            var arrowColumn = Assert.IsType<Grid>(anchor.Parent).ColumnDefinitions[Grid.GetColumn(anchor)];
            arrow.Width = 80;
            Flush(window);
            Assert.Equal(80, arrow.Width);
            Assert.Equal(48, arrowColumn.Width.Value);
            picker.Resources[MaterialTokens.Comp.DatePickerModal.NavigationButtonSize] = 44d;
            Flush(window);
            Assert.Equal(44, arrow.Width);
            Assert.Equal(44, arrowColumn.Width.Value);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void DateEditorsFillThePaddedWidthAndKeepTheSameDraftAcrossConstraintChanges()
    {
        using var clock = new MotionTestClockScope();
        var picker = new DateRangePicker {
            DisplayMode = DatePickerDisplayMode.Input, Culture = CultureInfo.GetCultureInfo("en-US"),
            ShowTitle = false, ShowHeadline = false, ShowModeToggle = false, AutoFocusInput = false,
            Width = 400
        };
        var window = Show(picker);
        try
        {
            window.SetRenderScaling(4);
            Flush(window);
            var fields = picker.GetVisualDescendants().OfType<TextBox>().ToArray();
            var row = Assert.IsType<DateInputRow>(fields[0].Parent);
            Assert.Equal(new Thickness(24, 10, 24, 16), row.Margin);
            Assert.Equal(172, fields[0].Bounds.Width);
            Assert.Equal(180, fields[1].Bounds.X);
            Assert.Equal(172, fields[1].Bounds.Width);
            Assert.Equal(24, fields[0].TranslatePoint(default, picker)!.Value.X);
            Assert.Equal(10, fields[0].TranslatePoint(default, picker)!.Value.Y);
            Assert.Equal(16, fields[0].GetVisualDescendants().OfType<Control>().Single(v => v.Name == "Supporting").Bounds.Height);

            fields[0].Text = "02292023";
            Flush(window);
            fields[0].SelectionStart = 1;
            fields[0].SelectionEnd = 4;
            picker.Width = 320;
            Flush(window);
            Assert.True(MaterialTextField.GetIsError(fields[0]));
            Assert.Equal(new Thickness(0, 0, 0, -4), fields[0].Margin);
            Assert.Equal(default, fields[1].Margin);
            Assert.True(fields[0].Bounds.Height > fields[1].Bounds.Height);
            Assert.Equal(132, fields[0].Bounds.Width);
            Assert.Equal(140, fields[1].Bounds.X);

            picker.Width = 359.75;
            Flush(window);
            Assert.Equal(151.75, fields[0].Bounds.Width);
            Assert.Equal(159.75, fields[1].Bounds.X);
            Assert.Equal(152, fields[1].Bounds.Width);
            picker.Resources[MaterialTokens.Comp.DatePickerModal.InputSpacing] = 12d;
            picker.Resources[MaterialTokens.Comp.TextField.SupportingPadding] = new Thickness(12, 6, 12, 2);
            picker.Resources[MaterialTokens.Comp.TextField.SupportingMinHeight] = 20d;
            Flush(window);
            Assert.Equal(149.75, fields[0].Bounds.Width);
            Assert.Equal(161.75, fields[1].Bounds.X);
            Assert.Equal(new Thickness(0, 0, 0, -8), fields[0].Margin);
            Assert.Equal(20, fields[1].GetVisualDescendants().OfType<Control>().Single(v => v.Name == "Supporting").Bounds.Height);

            picker.Resources[MaterialTokens.Comp.DatePickerModal.RangeInputWidth] = 120d;
            Flush(window);
            Assert.All(fields, field => Assert.Equal(120, field.Bounds.Width));
            picker.Resources[MaterialTokens.Comp.DatePickerModal.RangeInputWidth] = double.NaN;
            Flush(window);
            Assert.Equal(150, fields[1].Bounds.Width);
            Assert.Same(fields[0], picker.GetVisualDescendants().OfType<TextBox>().First());
            Assert.Equal("02/29/2023", fields[0].Text);
            Assert.Equal((1, 4), (fields[0].SelectionStart, fields[0].SelectionEnd));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void SingleEditorUsesAllAvailableWidthAndReservesAnEmptySupportingLine()
    {
        using var clock = new MotionTestClockScope();
        var picker = new DatePicker {
            DisplayMode = DatePickerDisplayMode.Input, AutoFocusInput = false, Width = 400,
            ShowTitle = false, ShowHeadline = false, ShowModeToggle = false
        };
        var window = Show(picker);
        try
        {
            var field = picker.GetVisualDescendants().OfType<TextBox>().Single();
            Assert.Equal(352, field.Bounds.Width);
            Assert.Equal(26, picker.Bounds.Height - field.Bounds.Height);
            picker.Width = 296;
            Flush(window);
            Assert.Equal(248, field.Bounds.Width);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ErrorTextMeasuresAtTheCurrentColumnWidthBeforeArrangement()
    {
        using var clock = new MotionTestClockScope();
        var picker = new DatePicker {
            DisplayMode = DatePickerDisplayMode.Input, AutoFocusInput = false, Width = 400,
            ShowTitle = false, ShowHeadline = false, ShowModeToggle = false,
            Culture = CultureInfo.GetCultureInfo("en-US")
        };
        var window = Show(picker);
        try
        {
            window.SetRenderScaling(4);
            var field = picker.GetVisualDescendants().OfType<TextBox>().Single();
            field.Text = "02";
            Flush(window);
            var support = field.GetVisualDescendants().OfType<Control>().Single(v => v.Name == "Supporting");
            Assert.Equal(352, field.Bounds.Width);
            Assert.Equal(20, support.Bounds.Height);
            picker.Resources[MaterialTokens.Comp.DatePickerModal.SingleInputWidth] = 280d;
            Flush(window);
            Assert.Equal(280, field.Bounds.Width);
            Assert.Equal(36, support.Bounds.Height);
            picker.Resources[MaterialTokens.Comp.DatePickerModal.SingleInputWidth] = double.NaN;
            Flush(window);
            Assert.Equal(352, field.Bounds.Width);
            Assert.Equal(20, support.Bounds.Height);
            picker.Width = 320;
            Flush(window);
            Assert.Equal(272, field.Bounds.Width);
            Assert.Equal(36, support.Bounds.Height);
            Assert.Equal("02/", field.Text);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ModeButtonCentersItsOwnPaddedSlotWhenTheHeadlineIsTaller()
    {
        using var clock = new MotionTestClockScope();
        var picker = new DateRangePicker {
            DisplayMode = DatePickerDisplayMode.Input, AutoFocusInput = false, Width = 320,
            Headline = new Border { Height = 76 }, ShowTitle = false
        };
        var window = Show(picker);
        try
        {
            var anchor = picker.GetVisualDescendants().OfType<TooltipBox>().Single(b => b.Name == "PART_ModeTooltip");
            Assert.Equal(14, anchor.Bounds.Y);
            Assert.Equal(48, anchor.Bounds.Height);
            picker.Headline = new Border { Height = 32 };
            Flush(window);
            Assert.Equal(0, anchor.Bounds.Y);
            Assert.Equal(48, anchor.Bounds.Height);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void InputTokenAliasUpdatesExistingFieldAndPreservesDraftAndSelection()
    {
        var picker = new DatePicker {
            DisplayMode = DatePickerDisplayMode.Input,
            Culture = CultureInfo.GetCultureInfo("en-US")
        };
        var width = new MaterialTokenKey<double>("test.date-input-width");
        picker.Resources[MaterialTokens.Comp.DatePickerModal.SingleInputWidth] = new TokenRef(width);
        picker.Resources[width] = 280d;
        var window = Show(picker);
        try
        {
            TextBox input = picker.GetVisualDescendants().OfType<TextBox>().Single(b => b.Name == "PART_DateInput");
            Assert.Equal(280d, input.Width);
            input.Text = "022";
            input.SelectionStart = 1;
            input.SelectionEnd = 2;
            string? draft = input.Text;
            int caret = input.CaretIndex;
            picker.Resources[width] = 264d;
            picker.Resources[MaterialTokens.Comp.DatePickerModal.InputMargin] = new Thickness(20, 18, 20, 14);
            Flush(window);

            Assert.Same(input, picker.GetVisualDescendants().OfType<TextBox>().Single(b => b.Name == "PART_DateInput"));
            Assert.Equal(264d, input.Width);
            Assert.Equal(draft, input.Text);
            Assert.Equal(caret, input.CaretIndex);
            Assert.Equal(1, input.SelectionStart);
            Assert.Equal(2, input.SelectionEnd);
            Assert.Null(picker.SelectedDate);
            Assert.Equal(new Thickness(20, 18, 20, 14), Assert.IsType<DateInputRow>(input.Parent).Margin);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void DayGridKeepsSevenColumnsSixRowsAndUsesIndependentCellDimensions()
    {
        var panel = new DateMonthPanel(new DateOnly(2024, 9, 1), CultureInfo.GetCultureInfo("en-US"),
            _ => true, _ => { }, _ => { });
        panel.Measure(Size.Infinity);
        Assert.Equal(new Size(336, 288), panel.DesiredSize);
        panel.DayCellWidth = 60;
        panel.DayCellHeight = 56;
        panel.Measure(Size.Infinity);
        Assert.Equal(new Size(420, 336), panel.DesiredSize);
        panel.Arrange(new Rect(0, 0, 436, 336));
        Button[] days = panel.GetVisualChildren().OfType<Button>().ToArray();
        Assert.Equal(new Rect(2, 0, 60, 56), days[0].Bounds);
        Assert.Equal(new Rect(374, 0, 60, 56), days[6].Bounds);
        Assert.Equal(new Rect(2, 56, 60, 56), days[7].Bounds);
        panel.RangeBrush = Brushes.Red;
        panel.RangeIndicatorHeight = 38;
        panel.RangeIndicatorTopOffset = 7;
        panel.UpdateSelection(new DateRange(new DateOnly(2024, 9, 2), new DateOnly(2024, 9, 10)));
        var drawing = new DrawingGroup();
        using (DrawingContext context = drawing.Open()) panel.Render(context);
        GeometryDrawing[] ranges = drawing.Children.OfType<GeometryDrawing>()
            .Where(d => d.Brush == Brushes.Red).ToArray();
        Assert.Equal(2, ranges.Length);
        // Fixed drawRangeBackground positions the endpoints at 1.5 and 2.5
        // sevenths. Across a line break it must cover both outer edges.
        Assert.Equal(new Rect(1.5 * (436d / 7), 7, 436 - 1.5 * (436d / 7), 38), ranges[0].Geometry!.Bounds);
        Assert.Equal(new Rect(0, 63, 2.5 * (436d / 7), 38), ranges[1].Geometry!.Bounds);
    }

    // DatePicker.kt: WeekDays and Month use the same SpaceEvenly Row. At width 320
    // the last cell has 8 DIP left after six 48 DIP cells and two 12 DIP margins.
    [AvaloniaTheory]
    [InlineData(320, 36, 304)]
    [InlineData(360, 36, 324)]
    [InlineData(400, 41, 359)]
    public void WeekdayAndDayCentersShareTheAvailableWidth(int width, int sunday, int saturday)
    {
        var picker = new DatePicker { Width = width, DisplayedMonth = new(2024, 2, 1), Culture = CultureInfo.GetCultureInfo("en-US") };
        var window = Show(picker);
        try
        {
            Assert.Equal(width, picker.Bounds.Width);
            var labels = picker.GetVisualDescendants().OfType<TextBlock>().Where(t => t.Classes.Contains("date-weekday")).ToArray();
            var days = picker.GetVisualDescendants().OfType<Button>().Where(b => b.Tag is DateOnly).ToArray();
            double Center(Control c) => c.TranslatePoint(new Point(c.Bounds.Width / 2, 0), picker)!.Value.X;
            Assert.Equal(sunday, Center(days[3]));
            Assert.Equal(saturday, Center(days[9]));
            Assert.Equal("S", labels[0].Text);
            Assert.Equal("Sunday", Avalonia.Automation.AutomationProperties.GetName(labels[0]));
            Assert.InRange(Math.Abs(Center(labels[0]) - sunday), 0, .5);
            Assert.InRange(Math.Abs(Center(labels[6]) - saturday), 0, .5);
            picker.Resources[MaterialTokens.Comp.DatePickerModal.CalendarHorizontalPadding] = new Thickness(8, 0);
            Flush(window);
            Assert.InRange(Math.Abs(Center(labels[0]) - Center(days[3])), 0, .5);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("en-US-u-fw-mon", 1, "Monday", "M")]
    [InlineData("en-US-u-rg-gbzzzz", 1, "Monday", "M")]
    [InlineData("de-DE", 1, "Montag", "M")]
    [InlineData("ar-EG", 6, "السبت", "س")]
    public void CalendarWeekUsesTheEffectiveRegionAndFirstDay(string name, int first, string day, string label)
    {
        var culture = (CultureInfo)CultureInfo.GetCultureInfo(name).Clone();
        var week = DesktopDateFormat.WeekFor(culture);
        Assert.Equal(first, week.First);
        Assert.Equal(day, week.Full[first]);
        Assert.Equal(label, week.Narrow[first]);
        culture.DateTimeFormat.FirstDayOfWeek = DayOfWeek.Thursday;
        Assert.Equal(4, DesktopDateFormat.WeekFor(culture).First);
    }

    [AvaloniaFact]
    public void CalendarOverridesUpdateExistingGridNavigationAndWeekdayRow()
    {
        var picker = new DatePicker { MinYear = 2024, MaxYear = 2024, DisplayedMonth = new DateOnly(2024, 9, 1) };
        var window = Show(picker);
        try
        {
            DateMonthPanel panel = picker.GetVisualDescendants().OfType<DateMonthPanel>().Single();
            picker.Resources[MaterialTokens.Comp.DatePickerModal.DayCellWidth] = 50d;
            picker.Resources[MaterialTokens.Comp.DatePickerModal.DayCellHeight] = 54d;
            picker.Resources[MaterialTokens.Comp.DatePickerModal.NavigationButtonSize] = 44d;
            picker.Resources[MaterialTokens.Comp.DatePickerModal.WeekdayRowHeight] = 42d;
            picker.Resources[MaterialTokens.Comp.DatePickerModal.ModeToggleSize] = 46d;
            Flush(window);
            Assert.Same(panel, picker.GetVisualDescendants().OfType<DateMonthPanel>().Single());
            Assert.Equal(324d, panel.Bounds.Height);
            Assert.All(panel.GetVisualChildren().OfType<Button>(), day => {
                Assert.Equal(50d, day.Bounds.Width);
                Assert.Equal(54d, day.Bounds.Height);
            });
            Assert.Equal(42d, picker.GetVisualDescendants().OfType<DateWeekdayRow>().Single().Height);
            Assert.All(picker.GetVisualDescendants().OfType<IconButton>().Where(b => b.Name != "PART_ModeToggle"), arrow => {
                Assert.Equal(44d, arrow.Width);
                var anchor = Assert.IsType<TooltipBox>(arrow.Parent);
                var row = Assert.IsType<Grid>(anchor.Parent);
                Assert.Equal(44d, row.ColumnDefinitions[Grid.GetColumn(anchor)].Width.Value);
                Assert.Equal(row.Bounds.Height / 2, arrow.TranslatePoint(new Point(0, arrow.Bounds.Height / 2), row)!.Value.Y);
                Assert.Equal(Assert.IsAssignableFrom<ISolidColorBrush>(anchor.Foreground).Color,
                    Assert.IsAssignableFrom<ISolidColorBrush>(arrow.Foreground).Color);
            });
            Button toggle = picker.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "PART_ModeToggle");
            Assert.Equal(46d, toggle.Height);
            Assert.Equal(46d, Assert.IsType<TooltipBox>(toggle.Parent).Width);
        }
        finally { window.Close(); }
    }

    private static MotionTestWindow Show(Control control)
    {
        var window = new MotionTestWindow { Width = 700, Height = 700 };
        window.Styles.Add(new Avalonia.Themes.Fluent.FluentTheme());
        window.Styles.Add(new MaterialTheme());
        control.HorizontalAlignment = HorizontalAlignment.Left;
        control.VerticalAlignment = VerticalAlignment.Top;
        window.Content = control;
        window.Show();
        Flush(window);
        return window;
    }

    private static void Flush(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }
}
