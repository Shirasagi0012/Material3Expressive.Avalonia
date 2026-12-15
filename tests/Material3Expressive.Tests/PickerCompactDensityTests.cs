using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Interaction;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Tokens;
using Xunit;
using CultureInfo = System.Globalization.CultureInfo;
using DatePicker = Material3Expressive.Components.DatePicker;
using TimePicker = Material3Expressive.Components.TimePicker;

namespace Material3Expressive.Tests;

public sealed class PickerCompactDensityTests
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void NativePickerShrinksTheFieldAndKeepsFiveRowsCentered(bool time)
    {
        Control picker = time ? new Avalonia.Controls.TimePicker() : new Avalonia.Controls.DatePicker();
        Control presenter = time ? new TimePickerPresenter { UseSeconds = true } : new DatePickerPresenter();
        var root = new StackPanel { HorizontalAlignment = HorizontalAlignment.Left, Children = { picker, presenter } };
        var density = Scope(root);
        var window = DialogTests.Show(root, 500, fluent: true);
        try
        {
            var field = picker.GetVisualDescendants().OfType<Button>().Single(x => x.Name == "PART_FlyoutButton");
            Assert.Equal(56, field.Bounds.Height);
            density.Children.Add(new CompactDensityTokenSource());
            Flush(window);
            Assert.Equal(32, field.Bounds.Height);
            Assert.Equal(time ? 180 : 224, picker.MinWidth);
            Assert.Equal(new Size(264, 198), presenter.Bounds.Size);
            var wheels = presenter.GetVisualDescendants().OfType<DateTimePickerPanel>().Where(x => x.IsEffectivelyVisible).ToArray();
            Assert.NotEmpty(wheels);
            Assert.All(wheels, wheel =>
            {
                Assert.Equal(32, wheel.ItemHeight);
                Assert.Equal(160, wheel.Bounds.Height);
                var selected = wheel.Children.OfType<ListBoxItem>().Single(x => x.IsSelected);
                Assert.Equal(32, selected.Bounds.Height);
                Assert.Equal(80, selected.TranslatePoint(new Point(0, 16), wheel)!.Value.Y);
            });
            field.MinHeight = 44;
            density.Children.Clear(); Flush(window);
            Assert.Equal(44, field.MinHeight);
            Assert.Equal(new Size(320, 304), presenter.Bounds.Size);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void PickerIconsShrinkWithinTheirButtonsAndRestoreTheirOwnStandardSizes()
    {
        using var clock = new MotionTestClockScope();
        var calendar = new CalendarDatePicker();
        var mode = new TimePickerDisplayModeToggle();
        var root = new StackPanel { Children = { calendar, mode } };
        var density = Scope(root);
        var window = DialogTests.Show(root, fluent: true);
        try
        {
            var opener = calendar.GetVisualDescendants().OfType<Button>().Single(x => x.Name == "PART_Button");
            var dateIcon = opener.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>().Single();
            var timeIcon = mode.GetVisualDescendants().OfType<Viewbox>().Single();
            density.Children.Add(new CompactDensityTokenSource()); Flush(window);
            Assert.Equal(208, calendar.MinWidth);
            Assert.InRange(calendar.Bounds.Height, 32, 36);
            Assert.Equal(32, opener.MinWidth);
            Assert.Equal(new Size(18, 18), dateIcon.Bounds.Size);
            Assert.Equal(new Size(18, 18), timeIcon.Bounds.Size);
            density.Children.Clear(); Flush(window);
            Assert.Equal(new Size(20, 20), dateIcon.Bounds.Size);
            Assert.Equal(new Size(24, 24), timeIcon.Bounds.Size);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void NativeCalendarRetainsSixWeekRowsAndSelectedDate()
    {
        var calendar = new Calendar { DisplayDate = new DateTime(2024, 2, 1), SelectedDate = new DateTime(2024, 2, 15) };
        var density = Scope(calendar);
        var window = DialogTests.Show(calendar, 500, fluent: true);
        try
        {
            calendar.Theme = (ControlTheme)window.FindResource("MaterialNativeCalendarTheme")!;
            density.Children.Add(new CompactDensityTokenSource()); Flush(window);
            var month = calendar.GetVisualDescendants().OfType<NativeCalendarMonthGrid>().Single();
            Assert.Equal(new Size(252, 220), month.Bounds.Size);
            Assert.Equal(7, month.RowDefinitions.Count);
            Assert.Equal(7, month.ColumnDefinitions.Count);
            Assert.All(month.RowDefinitions.Skip(1), row => Assert.Equal(32, row.Height.Value));
            Assert.All(month.Children.OfType<CalendarDayButton>(), b => Assert.Equal(28, b.Bounds.Height));
            Assert.Equal(new DateTime(2024, 2, 15), calendar.SelectedDate);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DateDialogKeepsAllSixWeeksClickableIncludingTheFinalDay(bool rtl)
    {
        using var clock = new MotionTestClockScope();
        var picker = new DatePicker { DisplayedMonth = new(2024, 3, 1), Culture = CultureInfo.GetCultureInfo("en-US") };
        var dialog = new DatePickerDialog { Content = picker, IsOpen = true, AnimateTransition = false,
            ConfirmButton = new Button { Content = "OK" } };
        var root = new Grid { Children = { dialog }, FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
        var density = Scope(root);
        var window = DialogTests.Show(root, 610);
        try
        {
            var month = picker.GetVisualDescendants().OfType<DateMonthPanel>().Single();
            var viewport = picker.GetVisualDescendants().OfType<DateMonthStrip>().Single();
            var days = month.GetVisualChildren().OfType<DateCellButton>().ToArray();
            var weekdays = picker.GetVisualDescendants().OfType<DateWeekdayRow>().Single();
            Assert.Equal(336, viewport.Bounds.Width);
            Assert.Equal(new Size(336, 288), month.Bounds.Size);
            Assert.Equal(weekdays.Bounds.Width, month.Bounds.Width);
            Assert.Equal(days[0].Bounds.Right, days[1].Bounds.Left);
            density.Children.Add(new CompactDensityTokenSource()); Flush(window);
            var container = window.GetVisualDescendants().OfType<DatePickerDialogColumn>().Single();
            Assert.Equal(268, container.Bounds.Width);
            Assert.True(container.Bounds.Height <= 384);
            Assert.Equal(new Size(252, 192), month.Bounds.Size);
            Assert.Equal(viewport.Bounds.Width, month.Bounds.Width);
            Assert.Equal(weekdays.Bounds.Width, month.Bounds.Width);
            Assert.Equal(days[0].Bounds.Right, days[1].Bounds.Left);
            var last = days[^1];
            Assert.Equal(new Rect(0, 160, 36, 32), last.Bounds);
            Assert.Equal(new Size(28, 28), last.GetVisualDescendants().OfType<MaterialSurface>().Single().Bounds.Size);
            Assert.Equal(28, month.RangeIndicatorHeight);
            Assert.Equal(2, month.RangeIndicatorTopOffset);
            using (window.CaptureRenderedFrame()) { }
            var center = last.TranslatePoint(new Point(18, 16), window)!.Value;
            window.MouseDown(center, MouseButton.Left);
            window.MouseUp(center, MouseButton.Left); Flush(window);
            Assert.Equal(new DateOnly(2024, 3, 31), picker.SelectedDate);
            density.Children.Clear(); Flush(window);
            Assert.Equal(new Size(336, 288), month.Bounds.Size);
            Assert.Equal(360, container.Bounds.Width);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void DateRangeInputsFitTheirContainerAndPreserveTheActiveDraft()
    {
        using var clock = new MotionTestClockScope();
        var picker = new DateRangePicker { DisplayMode = DatePickerDisplayMode.Input, Culture = CultureInfo.GetCultureInfo("en-US") };
        var density = Scope(picker);
        var window = DialogTests.Show(picker, 460, fluent: true);
        try
        {
            var start = picker.GetVisualDescendants().OfType<TextBox>().Single(x => x.Name == "PART_StartInput");
            var end = picker.GetVisualDescendants().OfType<TextBox>().Single(x => x.Name == "PART_EndInput");
            start.Focus();
            start.Text = "022";
            start.SelectionStart = 1; start.SelectionEnd = 2;
            Flush(window);
            var draft = start.Text;
            var selection = (start.SelectionStart, start.SelectionEnd);
            density.Children.Add(new CompactDensityTokenSource()); Flush(window);
            Assert.Equal(268, picker.GetVisualDescendants().OfType<DateEntryContainer>().Single().ContainerWidth);
            Assert.Equal(119, start.Bounds.Width);
            Assert.Equal(6, end.Bounds.Left - start.Bounds.Right);
            Assert.Equal(256, end.TranslatePoint(new Point(end.Bounds.Width, 0), picker)!.Value.X);
            Assert.True(start.IsFocused);
            Assert.Equal(draft, start.Text);
            Assert.Equal(selection, (start.SelectionStart, start.SelectionEnd));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TimeDialogRemeasuresItsFieldsAndActionsInPlace(bool vibrant)
    {
        using var clock = new MotionTestClockScope();
        var editor = new TimeInput { SelectedTime = new(12, 15), Is24Hour = true,
            Variant = vibrant ? TimePickerVariant.Vibrant : TimePickerVariant.Standard };
        var confirm = new Button { Content = "OK" };
        Material3Expressive.Foundation.Overlays.Dialog dialog = vibrant
            ? new VibrantTimePickerDialog { ConfirmButton = confirm }
            : new TimePickerDialog { ConfirmButton = confirm };
        dialog.Content = editor; dialog.IsOpen = true; dialog.AnimateTransition = false;
        var root = new Grid { Children = { dialog } };
        var density = Scope(root);
        var window = DialogTests.Show(root, 500);
        try
        {
            var layout = window.GetVisualDescendants().OfType<TimePickerDialogLayout>().Single();
            var hour = editor.GetVisualDescendants().OfType<TextBox>().Single(x => x.Name == "PART_HourInput");
            var standard = layout.Bounds.Size;
            hour.Text = "99"; Flush(window);
            density.Children.Add(new CompactDensityTokenSource()); Flush(window);
            Assert.Equal(vibrant ? 68 : 60, hour.Bounds.Height);
            Assert.Equal(vibrant ? 68 : 64, hour.Bounds.Width);
            Assert.Equal(vibrant ? 8 : 14, layout.HorizontalPadding);
            Assert.Equal(4, layout.Children.OfType<TimePickerDialogActions>().Single().Spacing);
            Assert.True(layout.Bounds.Width < standard.Width);
            Assert.True(confirm.Bounds.Height >= 28);
            Assert.False(editor.IsInputValid);
            Assert.Equal("99", hour.Text);
            density.Children.Clear(); Flush(window);
            Assert.Equal(vibrant ? 120 : 72, hour.Bounds.Height);
            Assert.Equal(standard.Width, layout.Bounds.Width);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void TimeAndNumberWheelsUseTheirOwnPitchWithoutChangingSelection()
    {
        using var clock = new MotionTestClockScope();
        var field = new ScrollField { Width = 100, Height = 88, State = new(60, 25) };
        var scroll = new TimeScroll { Is24Hour = false, SelectedTime = new(14, 37) };
        var root = new StackPanel { Children = { scroll, field } };
        var density = Scope(root);
        var window = DialogTests.Show(root, 440);
        try
        {
            var hour = scroll.GetVisualDescendants().OfType<ScrollField>().Single(x => x.Name == "PART_HourScroll");
            density.Children.Add(new CompactDensityTokenSource()); Flush(window);
            Assert.Equal(new Size(68, 88), hour.Bounds.Size);
            Assert.Equal(38, hour.State!.PageSize);
            Assert.Equal(38, field.State!.PageSize);
            Assert.Equal(25, field.State.SelectedOption);
            var selected = field.GetVisualDescendants().OfType<ScrollFieldNumber>().Single(x => x.IsSelected);
            Assert.Equal(40, selected.FontSize);
            scroll.Toggle = new Border { Width = 18, Height = 18 }; Flush(window);
            var side = scroll.GetVisualDescendants().OfType<TimeSideControlLayout>().Single();
            Assert.Equal(96, side.Bounds.Height);
            Assert.All(side.Children, x => Assert.Equal(32, x.Bounds.Height));
            Assert.All(scroll.GetVisualDescendants().OfType<ScrollField>(), x =>
            {
                Assert.Equal(41, x.State!.PageSize);
                Assert.Equal(94, x.Bounds.Height);
            });
            Assert.Equal(new TimeOnly(14, 37), scroll.SelectedTime);
            density.Children.Clear(); Flush(window);
            Assert.Equal(52, field.State.PageSize);
            Assert.Equal(140, side.Bounds.Height);
            Assert.Equal(25, field.State.SelectedOption);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ClockDialKeepsItsPointerAndLabelCoordinatesAlignedAcrossDensityChanges()
    {
        using var clock = new MotionTestClockScope();
        var picker = new TimePicker { Is24Hour = true, Layout = TimePickerLayout.Vertical,
            SelectedTime = new(0, 0), TouchExplorationEnabled = true };
        var density = Scope(picker);
        var window = DialogTests.Show(picker, 520, fluent: true);
        try
        {
            var face = picker.GetVisualDescendants().OfType<ClockFace>().Single();
            Assert.Equal(256, face.Bounds.Width);
            density.Children.Add(new CompactDensityTokenSource()); Flush(window);
            Assert.Equal(new Size(208, 208), face.Bounds.Size);
            Assert.Equal(24, face.Labels.Count);
            foreach (var index in new[] { 3, 15 })
            {
                var label = face.Labels[index];
                Assert.Equal(new Size(32, 32), label.Bounds.Size);
                Assert.Equal(16, MaterialInteraction.GetOrCreate(label).RippleRadius);
                using (window.CaptureRenderedFrame()) { }
                var point = label.TranslatePoint(new Point(16, 16), window)!.Value;
                window.MouseDown(point, MouseButton.Left);
                window.MouseUp(point, MouseButton.Left);
                for (int i = 0; i < 45; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(window); }
                Assert.Equal(index, picker.SelectedTime.Hour);
            }
            density.Children.Clear(); Flush(window);
            Assert.Equal(256, face.Bounds.Width);
            Assert.Equal(48, face.Labels[3].Bounds.Width);
            Assert.Equal(15, picker.SelectedTime.Hour);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void SheetGripPeekAndAnchorsTrackTheLivePresetAndHonorExplicitValues()
    {
        using var clock = new MotionTestClockScope();
        var scaffold = new BottomSheetScaffold { SheetContent = new Border { Height = 180 } };
        var density = Scope(scaffold);
        var window = DialogTests.Show(scaffold, 600, width: 800);
        try
        {
            var grip = scaffold.GetVisualDescendants().OfType<BottomSheetDragHandle>().Single();
            Assert.Equal(new Size(32, 48), grip.Bounds.Size);
            density.Children.Add(new CompactDensityTokenSource()); Flush(window);
            Assert.Equal(new Size(28, 28), grip.Bounds.Size);
            Assert.Equal(512, scaffold.SheetMaxWidth);
            Assert.Equal(36, scaffold.ContentPadding.Bottom);
            Assert.Equal(564, scaffold.State.BottomSheetState.CurrentOffset);
            scaffold.SheetPeekHeight = 48;
            grip.Padding = new Thickness(0, 8);
            density.Children.Clear(); Flush(window);
            Assert.Equal(20, grip.Bounds.Height);
            Assert.Equal(48, scaffold.ContentPadding.Bottom);
            Assert.Equal(552, scaffold.State.BottomSheetState.CurrentOffset);
        }
        finally { window.Close(); }
    }

    private static MaterialResource Scope(Control scope)
    {
        var source = new MaterialResource();
        scope.Resources.MergedDictionaries.Add(source);
        return source;
    }

    private static void Flush(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
    }
}
