using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.TestSupport;
using Xunit;
using DatePicker=Material3Expressive.Components.DatePicker;

namespace Material3Expressive.Tests;

public class DateKeyboardTests
{
    [AvaloniaFact]
    public void ArabicDateDigitsSurviveEditingValidationAndYearNavigation()
    {
        using var clock = new MotionTestClockScope();
        var culture = CultureInfo.GetCultureInfo("ar-EG");
        var picker = new DatePicker { SelectedDate = new(2024, 2, 10), DisplayedMonth = new(2024, 2, 1),
            MinYear = 2023, MaxYear = 2025, Culture = culture, DisplayMode = DatePickerDisplayMode.Input };
        var window = DialogTests.Show(picker, 560);
        try
        {
            var field = picker.GetVisualDescendants().OfType<TextBox>().Single();
            Assert.Equal("١٠/٠٢/٢٠٢٤", field.Text);
            var peer = Assert.IsAssignableFrom<IValueProvider>(ControlAutomationPeer.CreatePeerForElement(field));
            peer.SetValue("١١٠٢٢٠٢٤"); Flush();
            Assert.Equal(new DateOnly(2024, 2, 11), picker.SelectedDate);
            Assert.Equal("١١/٠٢/٢٠٢٤", field.Text);
            peer.SetValue("١١٠٢٢٠٢٦"); Flush();
            Assert.Null(picker.SelectedDate);
            Assert.Contains("٢٠٢٣", MaterialTextField.GetErrorMessage(field));
            Assert.Contains("٢٠٢٥", MaterialTextField.GetErrorMessage(field));
            picker.DisplayMode = DatePickerDisplayMode.Picker; Flush();
            var day = picker.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Tag, new DateOnly(2024, 2, 10)));
            Assert.Equal("١٠", day.Content);
            var toggle = picker.GetVisualDescendants().OfType<Button>().Single(b =>
                AutomationProperties.GetName(b) == DateTimeStrings.Get("DatePickerSwitchToYearSelection", culture));
            Assert.IsAssignableFrom<IInvokeProvider>(ControlAutomationPeer.CreatePeerForElement(toggle)).Invoke(); Flush();
            var year = picker.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Tag, 2024));
            Assert.Equal("٢٠٢٤", year.Content);
            Assert.Contains("٢٠٢٤", AutomationProperties.GetName(year));
        }
        finally { window.Close(); }
        void Flush() { Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); Dispatcher.UIThread.RunJobs(); }
    }

    [AvaloniaFact]
    public void ChangingCultureOnAnOpenCalendarUpdatesItsVisibleMonthAndNavigationActions()
    {
        var picker = new DatePicker { DisplayedMonth = new(2024, 2, 1), Culture = CultureInfo.GetCultureInfo("en-US") };
        var window = DialogTests.Show(picker, 560);
        try
        {
            var original = picker.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, "February 2024"));
            var culture = CultureInfo.GetCultureInfo("de-DE");
            picker.Culture = culture;
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var buttons = picker.GetVisualDescendants().OfType<Button>().ToArray();
            Assert.DoesNotContain(original, buttons);
            var month = Assert.Single(buttons, b => Equals(b.Content, "Februar 2024"));
            Assert.Equal(DateTimeStrings.Get("DatePickerSwitchToYearSelection", culture), AutomationProperties.GetName(month));
            Assert.Contains(buttons, b => AutomationProperties.GetName(b) == DateTimeStrings.Get("DatePickerSwitchToNextMonth", culture));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void SelectingYear_CancelsAnUnfinishedMonthAnimation()
    {
        using var clock = new MotionTestClockScope();
        var picker = new DatePicker { MinYear = 2023, MaxYear = 2025, DisplayedMonth = new(2024, 2, 1),
            Culture = CultureInfo.GetCultureInfo("en-US") };
        var window = DialogTests.Show(picker);
        try
        {
            for (var i = 0; i < 40; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(); }
            var strip = picker.GetVisualDescendants().OfType<DateMonthStrip>().Single();
            clock.Track(strip.AnimateToAsync(new(2024, 3, 1)));
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush();
            Assert.True(strip.IsScrollInProgress);
            Invoke(picker.GetVisualDescendants().OfType<Button>().Single(b =>
                AutomationProperties.GetName(b) == "Activate to change the year"));
            Flush();
            var targetMonth = picker.DisplayedMonth!.Value.Month;
            Invoke(picker.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Tag, 2025)));
            for (var i = 0; i < 60; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(); }
            Assert.False(strip.IsScrollInProgress);
            Assert.Equal(new DateOnly(2025, targetMonth, 1), picker.DisplayedMonth);
            Assert.Equal(0, strip.ScrollOffset);
        }
        finally { window.Close(); }
        static void Invoke(Button button) => Assert.IsAssignableFrom<IInvokeProvider>(ControlAutomationPeer.CreatePeerForElement(button)).Invoke();
        void Flush() { Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); Dispatcher.UIThread.RunJobs(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void CalendarTabs_UseEnabledEdges_AndHorizontalKeysSkipDisabledDays(bool rtl)
    {
        using var clock=new MotionTestClockScope();
        var picker=new DatePicker {MinYear=2024,MaxYear=2024,DisplayedMonth=new(2024,2,1),Culture=CultureInfo.GetCultureInfo("en-US"),
            FlowDirection=rtl?FlowDirection.RightToLeft:FlowDirection.LeftToRight,IsDateSelectable=date=>date.Day is not (1 or 3 or 29)};
        var after=new Button {Content="After dates"};
        var window=DialogTests.Show(new StackPanel {Children={picker,after}});
        try
        {
            var next=picker.GetVisualDescendants().OfType<Button>().Single(b=>AutomationProperties.GetName(b)=="Change to next month");
            Day(2).Focus();Key(Avalonia.Input.Key.Tab,RawInputModifiers.Shift);Assert.Same(next,window.FocusManager!.GetFocusedElement());
            Day(2).Focus();Key(rtl?Avalonia.Input.Key.Left:Avalonia.Input.Key.Right);Assert.Same(Day(4),window.FocusManager!.GetFocusedElement());
            Day(28).Focus();Key(Avalonia.Input.Key.Tab);Assert.Same(after,window.FocusManager!.GetFocusedElement());
            Day(28).Focus();Key(rtl?Avalonia.Input.Key.Left:Avalonia.Input.Key.Right);
            for(var i=0;i<70;i++){clock.AdvanceBy(TimeSpan.FromMilliseconds(16));Flush();}
            Assert.Equal(new DateOnly(2024,3,1),picker.DisplayedMonth);
            Assert.Equal(new DateOnly(2024,3,2),(window.FocusManager!.GetFocusedElement() as Button)?.Tag);
        }
        finally{window.Close();}
        Button Day(int day)=>picker.GetVisualDescendants().OfType<Button>().Single(b=>Equals(b.Tag,new DateOnly(2024,2,day)));
        void Key(Key key,RawInputModifiers modifiers=RawInputModifiers.None)
        {window.KeyPress(key,modifiers,PhysicalKey.None,null);window.KeyRelease(key,modifiers,PhysicalKey.None,null);Flush();}
        void Flush(){Dispatcher.UIThread.RunJobs();window.UpdateLayout();Dispatcher.UIThread.RunJobs();}
    }
    [AvaloniaFact]
    public void YearTabRespectsTheScrolledGridAndDoesNotReturnToAnOffscreenSelection()
    {
        using var clock = new MotionTestClockScope();
        var picker = new DatePicker { MinYear = 1900, MaxYear = 2100, DisplayedMonth = new(2024, 2, 1),
            Culture = CultureInfo.GetCultureInfo("en-US"), IsYearSelectable = year => year > 1902 };
        var window = DialogTests.Show(picker);
        try
        {
            var menu = picker.GetVisualDescendants().OfType<Button>().Single(b => b.Content is "February 2024");
            Assert.IsAssignableFrom<IInvokeProvider>(ControlAutomationPeer.CreatePeerForElement(menu)).Invoke();
            for (var i = 0; i < 40; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
            Assert.True(menu.Focus());
            var grid = picker.GetVisualDescendants().OfType<DatePickerLazyColumn>().Single();
            grid.ScrollToRow(0);
            window.UpdateLayout();
            window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.None, null);
            window.KeyRelease(Key.Tab, RawInputModifiers.None, PhysicalKey.None, null);
            window.UpdateLayout();
            Assert.Equal(0, grid.FirstVisibleIndex);
            var year = Assert.IsAssignableFrom<Button>(window.FocusManager!.GetFocusedElement());
            Assert.InRange(Assert.IsType<int>(year.Tag), 1903, 1905);
            Assert.Equal(new DateOnly(2024, 2, 1), picker.DisplayedMonth);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void DisabledYearGridKeepsTheMenuOnOpenAndLetsTabLeave()
    {
        using var clock = new MotionTestClockScope();
        var picker = new DatePicker { MinYear = 2023, MaxYear = 2025, DisplayedMonth = new(2024, 2, 1),
            Culture = CultureInfo.GetCultureInfo("en-US"), IsYearSelectable = _ => false };
        var next = new Button { Content = "Continue" };
        var window = DialogTests.Show(new StackPanel { Children = { picker, next } });
        try
        {
            var menu = picker.GetVisualDescendants().OfType<Button>().Single(b => b.Content is "February 2024");
            Assert.True(menu.Focus());
            Assert.IsAssignableFrom<IInvokeProvider>(ControlAutomationPeer.CreatePeerForElement(menu)).Invoke();
            for (var i = 0; i < 40; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
            Assert.Same(menu, window.FocusManager!.GetFocusedElement());
            window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.None, null);
            window.KeyRelease(Key.Tab, RawInputModifiers.None, PhysicalKey.None, null);
            Assert.Same(next, window.FocusManager!.GetFocusedElement());
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void OpeningYearOverlayDoesNotReclaimFocusFromALaterRequest()
    {
        var picker = new DatePicker { DisplayedMonth = new(2024, 2, 1), Culture = CultureInfo.GetCultureInfo("en-US") };
        var next = new Button { Content = "Continue" };
        var window = DialogTests.Show(new StackPanel { Children = { picker, next } });
        try
        {
            var menu = picker.GetVisualDescendants().OfType<Button>().Single(b => b.Content is "February 2024");
            Assert.True(menu.Focus());
            menu.Click += (_, _) => Assert.True(next.Focus());
            Assert.IsAssignableFrom<IInvokeProvider>(ControlAutomationPeer.CreatePeerForElement(menu)).Invoke();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.Same(next, window.FocusManager!.GetFocusedElement());
        }
        finally { window.Close(); }
    }

    // date-year-grid.focus.* invokes the fixed Core FocusManager on real year cells.
    [AvaloniaTheory]
    [InlineData(false, 2023, 1, 2029, 2026, 2027, 456)]
    [InlineData(true, 2023, 1, 2029, 2026, 2027, 456)]
    [InlineData(false, 2024, -2, 2019)]
    [InlineData(true, 2024, -2, 2019)]
    [InlineData(false, 2024, 6, 2041)]
    [InlineData(true, 2024, 6, 2041)]
    [InlineData(false, 2024, 6, 2043, 2041, 2042)]
    [InlineData(false, 2024, 6, -1, 2041, 2052)]
    public void YearDirectionUsesVisibleGeometryThenIncrementalSearch(bool rtl, int initial, int moves, int expected,
        int disabledFrom = 0, int disabledTo = 0, int width = 360)
    {
        using var clock = new MotionTestClockScope();
        var picker = new DatePicker
        {
            MinYear = 1900, MaxYear = 2099, DisplayedMonth = new(initial, 2, 1),
            Culture = CultureInfo.GetCultureInfo("en-US"), Width = width,
            FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
            IsYearSelectable = year => year < disabledFrom || year > disabledTo
        };
        var after = new Button { Content = "Continue" };
        var window = DialogTests.Show(new StackPanel { Children = { picker, after } }, 680);
        try
        {
            var menu = picker.GetVisualDescendants().OfType<Button>().Single(b => AutomationProperties.GetName(b) == "Activate to change the year");
            Assert.IsAssignableFrom<IInvokeProvider>(ControlAutomationPeer.CreatePeerForElement(menu)).Invoke();
            Advance();
            var grid = picker.GetVisualDescendants().OfType<DatePickerLazyColumn>().Single();
            var selected = grid.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Tag, initial));
            Assert.True(selected.Focus());
            var key = moves < 0 ? Key.Up : Key.Down;
            for (var step = 0; step < Math.Abs(moves); step++)
            {
                window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
                window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);
                Advance();
            }
            var result = window.FocusManager!.GetFocusedElement();
            if (expected < 0) Assert.Same(after, result);
            else Assert.Equal(expected, Assert.IsAssignableFrom<Button>(result).Tag);
            Assert.InRange(grid.Children.Count, 6, 8);
            Assert.Equal(new DateOnly(initial, 2, 1), picker.DisplayedMonth);
        }
        finally { window.Close(); }

        void Advance()
        {
            for (var frame = 0; frame < 40; frame++)
            {
                clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
            }
        }
    }

    [AvaloniaFact]
    public void YearRelocationRemeasuresAgainAfterDiscardingTheFirstLine()
    {
        using var clock = new MotionTestClockScope();
        var picker = new DatePicker
        {
            MinYear = 1900, MaxYear = 2099, Width = 360,
            DisplayedMonth = new(2024, 2, 1), Culture = CultureInfo.GetCultureInfo("en-US")
        };
        var window = DialogTests.Show(picker, 560);
        try
        {
            window.SetRenderScaling(4);
            window.UpdateLayout();
            var menu = picker.GetVisualDescendants().OfType<Button>().Single(b => AutomationProperties.GetName(b) == "Activate to change the year");
            Assert.IsAssignableFrom<IInvokeProvider>(ControlAutomationPeer.CreatePeerForElement(menu)).Invoke();
            for (var frame = 0; frame < 40; frame++) Advance();
            var grid = picker.GetVisualDescendants().OfType<DateYearGrid>().Single();
            var cell = grid.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Tag, 2039));
            Assert.True(cell.Focus());
            for (var frame = 0; frame < 32; frame++) Advance();
            Assert.Equal(298, cell.TranslatePoint(default, grid)!.Value.Y);
            window.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.None, null);
            window.KeyRelease(Key.Down, RawInputModifiers.None, PhysicalKey.None, null);
            // Fixed Core, date-year-grid.focus.motion, move-6 at 4 physical pixels per DIP.
            double[] expected = [298, 291.25, 279, 268.25, 259, 253, 250, 248, 246.75, 246.25];
            foreach (var y in expected)
            {
                Advance();
                Assert.Equal(y, cell.TranslatePoint(default, grid)!.Value.Y);
            }
        }
        finally { window.Close(); }

        void Advance()
        {
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }

    [AvaloniaFact]
    public void YearGridOnlyRealizesVisibleRowsAndKeepsSelectionWhenScrolling()
    {
        using var clock = new MotionTestClockScope();
        var picker = new DatePicker { MinYear = 1, MaxYear = 9999, DisplayedMonth = new(7500, 2, 1),
            Culture = CultureInfo.GetCultureInfo("en-US") };
        var window = DialogTests.Show(picker);
        try
        {
            var month = picker.GetVisualDescendants().OfType<Button>().Single(b => AutomationProperties.GetName(b) == "Activate to change the year");
            Assert.DoesNotContain(picker.GetVisualDescendants().OfType<Button>(), b => b.Tag is int);
            Assert.IsAssignableFrom<IInvokeProvider>(ControlAutomationPeer.CreatePeerForElement(month)).Invoke();
            for (var i = 0; i < 40; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
            var grid = picker.GetVisualDescendants().OfType<DatePickerLazyColumn>().Single();
            Assert.Equal((7500 - 1 - 3) / 3, grid.FirstVisibleIndex);
            Assert.InRange(grid.Children.Count, 6, 8);
            grid.Consume(104); window.UpdateLayout();
            Assert.Equal((7500 - 1 - 3) / 3 + 2, grid.FirstVisibleIndex);
            Assert.Equal(new DateOnly(7500, 2, 1), picker.DisplayedMonth);
            var edge = grid.GetVisualDescendants().OfType<Button>().OrderBy(b => (int)b.Tag!).Last();
            Assert.True(edge.Focus());
            window.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.None, null);
            window.KeyRelease(Key.Down, RawInputModifiers.None, PhysicalKey.None, null);
            for (var i = 0; i < 40; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
            // As in date-year-grid.focus.end-column (2040 -> 2041), the
            // next offscreen item participates before the rest of its row.
            Assert.Equal((int)edge.Tag! + 1, (window.FocusManager!.GetFocusedElement() as Button)?.Tag);
            grid.ScrollToRow(3332); window.UpdateLayout();
            Assert.False(grid.CanScrollNext);
            var last = grid.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Tag, 9999));
            Assert.IsAssignableFrom<IInvokeProvider>(ControlAutomationPeer.CreatePeerForElement(last)).Invoke();
            Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            Assert.Equal(new DateOnly(9999, 2, 1), picker.DisplayedMonth);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void MonthNavigationMirrorsArrowsAndReplacesTooltipsWithTheYearMenu(bool rtl)
    {
        using var clock = new MotionTestClockScope();
        var picker = new DatePicker { DisplayedMonth = new(2024, 2, 1), Culture = CultureInfo.GetCultureInfo("en-US"),
            FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
        var window = DialogTests.Show(picker, 560);
        try
        {
            Frames();
            var month = picker.GetVisualDescendants().OfType<Button>().Single(b => AutomationProperties.GetName(b) == "Activate to change the year");
            var surface = month.GetVisualDescendants().OfType<MaterialSurface>().Single();
            Assert.Equal(48, month.Bounds.Height);
            Assert.Equal(40, surface.Bounds.Height);
            var height = Material3Expressive.Tokens.MaterialTokens.Comp.DatePickerModal.MonthButtonHeight;
            picker.Resources[height] = 52d;
            window.UpdateLayout();
            Assert.Equal(52, surface.Bounds.Height);
            picker.Resources.Remove(height);
            window.UpdateLayout();
            Assert.Equal(40, surface.Bounds.Height);
            var caret = month.GetVisualDescendants().OfType<MaterialIcon>().Single();
            var label = month.GetVisualDescendants().OfType<TextBlock>().Single(b => b.Text == "February 2024");
            Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(label));
            var boxes = picker.GetVisualDescendants().OfType<TooltipBox>().Where(box => box.Name != "PART_ModeTooltip").ToArray();
            Assert.Equal(2, boxes.Length);
            foreach (var box in boxes)
            {
                var button = Assert.IsType<IconButton>(box.Content);
                Assert.True(Assert.IsType<MaterialIcon>(button.Content).AutoMirror);
                Assert.Equal(AutomationProperties.GetName(button), Assert.IsType<PlainTooltip>(box.Tooltip).Content);
                Assert.Equal(TooltipAnchorPosition.Above, box.AnchorPosition);
            }
            Invoke(month); Frames();
            Assert.DoesNotContain(picker.GetVisualDescendants().OfType<TooltipBox>(), box => box.Name != "PART_ModeTooltip");
            Assert.Equal(180, Assert.IsType<RotateTransform>(caret.RenderTransform).Angle);
            Assert.Equal(AutomationProperties.GetName(month), caret.ContentDescription);
            Assert.NotEqual("Activate to change the year", caret.ContentDescription);
            Invoke(month); Frames();
            Assert.Null(caret.RenderTransform);
            Assert.Equal(2, picker.GetVisualDescendants().OfType<TooltipBox>().Where(box => box.Name != "PART_ModeTooltip").Count());
        }
        finally { window.Close(); }
        void Frames() { for (var i = 0; i < 40; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); } }
        static void Invoke(Button button) => ((IInvokeProvider)ControlAutomationPeer.CreatePeerForElement(button)!).Invoke();
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void YearPicker_FocusesDisplayedYear_TraversesGrid_AndTabsOut(bool rtl)
    {
        using var clock=new MotionTestClockScope();
        var picker=new DatePicker { MinYear=2023,MaxYear=2025,DisplayedMonth=new(2024,2,1),Culture=CultureInfo.GetCultureInfo("en-US"),
            FlowDirection=rtl?FlowDirection.RightToLeft:FlowDirection.LeftToRight };
        var after=new Button {Content="After dates"};
        var window=DialogTests.Show(new StackPanel {Children={picker,after}});
        try
        {
            var month=picker.GetVisualDescendants().OfType<Button>().Single(b=>AutomationProperties.GetName(b)=="Activate to change the year");
            Assert.IsAssignableFrom<IInvokeProvider>(ControlAutomationPeer.CreatePeerForElement(month)).Invoke();Flush();
            for(var i=0;i<40;i++){clock.AdvanceBy(TimeSpan.FromMilliseconds(16));Flush();}
            Assert.Equal(2024,FocusedYear());
            Key(rtl?Avalonia.Input.Key.Left:Avalonia.Input.Key.Right);Assert.Equal(2025,FocusedYear());
            Key(Avalonia.Input.Key.Tab,RawInputModifiers.Shift);Assert.Same(month,window.FocusManager!.GetFocusedElement());
            Key(Avalonia.Input.Key.Tab);Assert.Equal(2024,FocusedYear());
            Key(Avalonia.Input.Key.Tab);Assert.Same(after,window.FocusManager!.GetFocusedElement());
            Key(Avalonia.Input.Key.Tab,RawInputModifiers.Shift);Assert.Equal(2024,FocusedYear());
            Key(rtl?Avalonia.Input.Key.Left:Avalonia.Input.Key.Right);Key(Avalonia.Input.Key.Enter);
            for(var i=0;i<40;i++){clock.AdvanceBy(TimeSpan.FromMilliseconds(16));Flush();}
            Assert.Equal(new DateOnly(2025,2,1),picker.DisplayedMonth);
        }
        finally{window.Close();}
        int? FocusedYear()=>(window.FocusManager!.GetFocusedElement() as Button)?.Tag as int?;
        void Key(Key key,RawInputModifiers modifiers=RawInputModifiers.None)
        {window.KeyPress(key,modifiers,PhysicalKey.None,null);window.KeyRelease(key,modifiers,PhysicalKey.None,null);Flush();}
        void Flush(){Dispatcher.UIThread.RunJobs();window.UpdateLayout();Dispatcher.UIThread.RunJobs();}
    }
}
