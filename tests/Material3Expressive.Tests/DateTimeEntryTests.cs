using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ComposeAnimation;
using ComposeAnimation.TestSupport;
using Material3Expressive.Components;
using Material3Expressive.Styles;
using Xunit;
using DatePicker = Material3Expressive.Components.DatePicker;
using TimePicker = Material3Expressive.Components.TimePicker;

namespace Material3Expressive.Tests;

public class DateTimeEntryTests
{
    [AvaloniaTheory]
    [InlineData("ar-SA", "١٠/٠٢/١٩٠٠", "١٠٠٢٢٠٩٠", "١٠/٠٢/٢١٠٠")]
    [InlineData("fa-IR", "۱۹۰۰/۰۲/۱۰", "۲۰۹۰۰۲۱۰", "۲۱۰۰/۰۲/۱۰")]
    [InlineData("ja-JP-u-ca-japanese", "1900/02/10", "20900210", "2100/02/10")]
    [InlineData("en-US-u-rg-gbzzzz", "10/02/1900", "10022090", "10/02/2100")]
    [InlineData("ar-SA-u-ca-islamic-umalqura", "١٠/٠٢/١٩٠٠", "١٠٠٢٢٠٩٠", "١٠/٠٢/٢١٠٠")]
    [InlineData("th-TH-u-ca-buddhist", "10/02/2443", "10022633", "10/02/2643")]
    public void DateInput_RoundTripsGregorianDatesAcrossTheDefaultYearRange(
        string tag, string initial, string edit, string last)
    {
        var picker = new DatePicker
        {
            Culture = CultureInfo.GetCultureInfo(tag), DisplayMode = DatePickerDisplayMode.Input,
            SelectedDate = new(1900, 2, 10)
        };
        var window = Show(picker);
        try
        {
            var field = Part<TextBox>(picker, "PART_DateInput");
            Assert.Equal(initial, field.Text);
            var provider = Assert.IsAssignableFrom<IValueProvider>(ControlAutomationPeer.CreatePeerForElement(field));
            provider.SetValue(edit); Flush(window);
            Assert.Equal(new DateOnly(2090, 2, 10), picker.SelectedDate);
            Assert.False(MaterialTextField.GetIsError(field));
            picker.SelectedDate = new(2100, 2, 10); Flush(window);
            Assert.Equal(last, field.Text);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("ar-SA", "١٠/٠٢/٢٠٢٤", "١٥٠٢٢٠٢٤", "١٠/٠٢/٢٠٩٠")]
    [InlineData("ja-JP-u-ca-japanese", "2024/02/10", "20240215", "2090/02/10")]
    [InlineData("en-US-u-rg-gbzzzz", "10/02/2024", "15022024", "10/02/2090")]
    [InlineData("fa-IR", "۲۰۲۴/۰۲/۱۰", "۲۰۲۴۰۲۱۵", "۲۰۹۰/۰۲/۱۰")]
    public void RangeInput_UsesGregorianDatesForBothEndpoints(
        string tag, string start, string edit, string future)
    {
        var picker = new DateRangePicker
        {
            Culture = CultureInfo.GetCultureInfo(tag), DisplayMode = DatePickerDisplayMode.Input,
            SelectedRange = new(new(2024, 2, 10), new(2090, 2, 10))
        };
        var window = Show(picker);
        try
        {
            var end = Part<TextBox>(picker, "PART_EndInput");
            Assert.Equal(start, Part<TextBox>(picker, "PART_StartInput").Text);
            Assert.Equal(future, end.Text);
            var provider = Assert.IsAssignableFrom<IValueProvider>(ControlAutomationPeer.CreatePeerForElement(end));
            provider.SetValue(edit); Flush(window);
            Assert.Equal(new DateRange(new(2024, 2, 10), new(2024, 2, 15)), picker.SelectedRange);
            Assert.False(MaterialTextField.GetIsError(end));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("ar-SA", "فبراير ٢٠٩٠")]
    [InlineData("fa-IR", "فوریه ۲۰۹۰")]
    [InlineData("ar-SA-u-ca-islamic-nu-latn", "فبراير 2090")]
    public void DateNavigation_UsesTheDesktopGregorianMonthAndYear(string tag, string month)
    {
        var picker = new DatePicker { Culture = CultureInfo.GetCultureInfo(tag), DisplayedMonth = new(2024, 2, 1) };
        var window = Show(picker);
        try
        {
            picker.DisplayedMonth = new(2090, 2, 1); Flush(window);
            Assert.Contains(picker.GetVisualDescendants().OfType<Button>(), button => Equals(button.Content, month));
        }
        finally { window.Close(); }
    }

    [Fact]
    public void SaudiMonthUsesTheDesktopPatternWhenIcuAlreadyReturnsGregorian()
    {
        var culture = new CultureInfo("ar-SA", useUserOverride: false);
        culture.DateTimeFormat.Calendar = new GregorianCalendar();
        culture.DateTimeFormat.YearMonthPattern = "MMMM yyyy g";
        Assert.Equal("فبراير ٢٠٩٠", DesktopDateFormat.FormatMonth(new(2090, 2, 1), culture));
    }

    // scripts/ExportDesktopDates.java and the reference JDK 25's localizedBy and LLLL yyyy.
    [Theory]
    // JDK 25 returns empty regional patterns here. Use the parent calendar's nonempty
    // pattern for each missing style, including the screen reader description.
    [InlineData("fr-BE-u-ca-japanese", "10 févr. 6 Reiwa", "samedi 10 février 6 Reiwa", "février 6")]
    [InlineData("fr-CH-u-ca-roc", "10 févr. 113 RdC", "samedi, 10 février 113 RdC", "février 2024")]
    [InlineData("zh-SG-u-ca-islamic-umalqura", "伊斯兰历1445年7月29日", "伊斯兰历1445年7月29日星期六", "二月 2024")]
    [InlineData("ja-JP-u-ca-japanese", "令和6年2月10日", "令和6年2月10日土曜日", "2月 6")]
    [InlineData("en-US-u-ca-japanese", "Feb 10, 6 Reiwa", "Saturday, February 10, 6 Reiwa", "February 6")]
    [InlineData("zh-TW-u-ca-roc", "民國113年2月10日", "民國113年2月10日 星期六", "2月 2024")]
    [InlineData("th-TH-u-ca-buddhist", "10 ก.พ. 2567", "วันเสาร์ที่ 10 กุมภาพันธ์ พ.ศ. 2567", "กุมภาพันธ์ 2567")]
    [InlineData("th-TH", "10 ก.พ. 2024", "วันเสาร์ที่ 10 กุมภาพันธ์ ค.ศ. 2024", "กุมภาพันธ์ 2567")]
    [InlineData("ar-SA-u-ca-islamic-umalqura", "٢٩ رجب ١٤٤٥ هـ", "السبت، ٢٩ رجب ١٤٤٥ هـ", "فبراير ٢٠٢٤")]
    [InlineData("en-US-u-rg-gbzzzz", "10 Feb 2024", "Saturday, 10 February 2024", "February 2024")]
    [InlineData("ru-RU", "10 февр. 2024 г.", "суббота, 10 февраля 2024 г.", "февраль 2024")]
    public void DesktopChronologySeparatesHeaderDescriptionAndNavigation(string tag, string header,
        string description, string month)
    {
        var culture = CultureInfo.GetCultureInfo(tag);
        var date = new DateOnly(2024, 2, 10);
        Assert.Equal(header, DatePickerHeaderText.Format(date, culture, null, false));
        Assert.Equal(description, DatePickerHeaderText.Format(date, culture, null, true));
        Assert.Equal(month, DesktopDateFormat.FormatMonth(date, culture));
    }

    [Theory]
    [InlineData("ja-JP-u-ca-japanese", 1989, 1, 8, "平成1年1月8日", "1月 元")]
    [InlineData("ja-JP-u-ca-japanese", 2019, 4, 30, "平成31年4月30日", "4月 31")]
    [InlineData("ja-JP-u-ca-japanese", 2019, 5, 1, "令和1年5月1日", "5月 元")]
    [InlineData("zh-TW-u-ca-roc", 1900, 1, 1, "民國前12年1月1日", "1月 1900")]
    [InlineData("ar-SA-u-ca-islamic-umalqura", 1900, 1, 1, "٢٩ شعبان ١٣١٧ هـ", "يناير ١٩٠٠")]
    [InlineData("ar-SA-u-ca-islamic-umalqura", 2100, 12, 31, "٢٩ شوال ١٥٢٤ هـ", "ديسمبر ٢١٠٠")]
    public void CalendarNamesHonorEraBoundariesAndThePickerRange(string tag, int year, int month, int day,
        string header, string monthLabel)
    {
        var culture = CultureInfo.GetCultureInfo(tag);
        var date = new DateOnly(year, month, day);
        Assert.Equal(header, DesktopDateFormat.Format(date, culture, false));
        Assert.Equal(monthLabel, DesktopDateFormat.FormatMonth(date, culture));
    }

    [Theory]
    [InlineData("he-IL-u-ca-hebrew", "d.M.y", "פברואר 2090")]
    [InlineData("en-US-u-ca-japanese", "M/d/yy", "February 72")]
    [InlineData("en-US-u-rg-gbzzzz", "dd/MM/y", "February 2090")]
    public void DesktopShortInputAndMonthFollowSeparateJdkPatterns(string tag, string pattern, string month)
    {
        var culture = CultureInfo.GetCultureInfo(tag);
        var date = new DateOnly(2090, 2, 1);
        Assert.Equal(pattern, DesktopDateFormat.NumericInput(culture).Pattern);
        Assert.Equal(month, DesktopDateFormat.FormatMonth(date, culture));
    }

    [Theory]
    [InlineData("gl-ES-u-ca-roc", "venres, 1 de xaneiro de 109 R.O.C.")]
    [InlineData("gl-u-ca-roc", "venres, 1 de xaneiro de 110 R.O.C.")]
    [InlineData("gl-ES-u-ca-japanese", "venres, 1 de xaneiro de 2020 Reiwa")]
    public void NonIsoWeekYearRespectsTheEffectiveRegion(string tag, string description) =>
        Assert.Equal(description, DesktopDateFormat.Format(new DateOnly(2021, 1, 1), CultureInfo.GetCultureInfo(tag), true));

    [AvaloniaFact]
    public void DateSelection_PreservesBinding_RespectsBlackout_AndChangesMonth()
    {
        using var clock = new MotionTestClockScope();
        var source = new DatePicker { SelectedDate = new(2024, 2, 15) };
        var picker = new DatePicker { DisplayedMonth = new(2024, 2, 1), Culture = CultureInfo.GetCultureInfo("en-US"),
            IsDateSelectable = d => d.Day != 16 };
        picker.Bind(DatePicker.SelectedDateProperty, new Binding(nameof(DatePicker.SelectedDate)) { Source=source, Mode=BindingMode.TwoWay });
        var window=Show(picker);
        try
        {
            Assert.False(Day(picker, new(2024,2,16)).IsEnabled);
            Invoke(Day(picker,new(2024,2,29))); Flush(window);
            Assert.Equal(new DateOnly(2024,2,29),source.SelectedDate);
            source.SelectedDate=new(2024,2,28); Flush(window);
            Assert.Contains("selected",Day(picker,new(2024,2,28)).Classes);
            Invoke(picker.GetVisualDescendants().OfType<Button>().Single(b => AutomationProperties.GetName(b) == "Change to next month")); Flush(window);
            for(var i=0;i<60;i++){clock.AdvanceBy(TimeSpan.FromMilliseconds(16));Flush(window);}
            Assert.Equal(new DateOnly(2024,3,1),picker.DisplayedMonth);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void RangeSelection_Completes_AndRestartsOnEarlierOrThirdDate()
    {
        var picker=new DateRangePicker { MinYear=2024,MaxYear=2024,DisplayedMonth=new(2024,1,1),Culture=CultureInfo.GetCultureInfo("en-US") };
        var window=Show(picker);
        try
        {
            Invoke(Day(picker,new(2024,1,10))); Flush(window);
            Assert.Equal(new DateRange(new(2024,1,10),null),picker.SelectedRange);
            Invoke(Day(picker,new(2024,1,5))); Flush(window);
            Assert.Equal(new DateRange(new(2024,1,5),null),picker.SelectedRange);
            Invoke(Day(picker,new(2024,1,20))); Flush(window);
            Assert.Equal(new DateRange(new(2024,1,5),new(2024,1,20)),picker.SelectedRange);
            Invoke(Day(picker,new(2024,1,25))); Flush(window);
            Assert.Equal(new DateRange(new(2024,1,25),null),picker.SelectedRange);
        }
        finally {window.Close();}
    }

    [AvaloniaFact]
    public void DateInput_RejectsInvalidLeapDay_AndKeepsEditableText()
    {
        var picker=new DatePicker {DisplayMode=DatePickerDisplayMode.Input,Culture=CultureInfo.GetCultureInfo("en-US")};
        var window=Show(picker);
        try
        {
            var field=picker.GetVisualDescendants().OfType<TextBox>().Single(box => box.Name=="PART_DateInput");
            field.Text="02292023"; Flush(window);
            Assert.Null(picker.SelectedDate); Assert.True(MaterialTextField.GetIsError(field));
            Assert.Contains("2023",field.Text);
            field.Text="02292024"; Flush(window);
            Assert.Equal(new DateOnly(2024,2,29),picker.SelectedDate); Assert.False(MaterialTextField.GetIsError(field));
            Invoke(picker.GetVisualDescendants().OfType<Button>().Single(b=>b.Name=="PART_ModeToggle")); Flush(window);
            Assert.Equal(DatePickerDisplayMode.Picker,picker.DisplayMode);
            Assert.Contains("selected",Day(picker,new(2024,2,29)).Classes);
        }
        finally {window.Close();}
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void TimeInput_InvalidDraftDoesNotPublish_ValidFieldsAndPeriodsDo(bool clock24)
    {
        var picker=new TimeInput {SelectedTime=new(14,30),Is24Hour=clock24};
        var window=Show(picker);
        try
        {
            var hour=Part<TextBox>(picker,"PART_HourInput"); var minute=Part<TextBox>(picker,"PART_MinuteInput");
            minute.Text="75"; Flush(window);
            Assert.False(picker.IsInputValid); Assert.Equal(new TimeOnly(14,30),picker.SelectedTime);
            hour.Focus(); Flush(window); Assert.Equal("75",minute.Text); Assert.False(picker.IsInputValid);
            minute.Text="45"; Flush(window);
            Assert.True(picker.IsInputValid); Assert.Equal(new TimeOnly(14,45),picker.SelectedTime);
            hour.Text=clock24?"23":"11"; Flush(window);
            Assert.Equal(new TimeOnly(23,45),picker.SelectedTime);
            if(!clock24)
            {
                Invoke(picker.GetVisualDescendants().OfType<Button>().Single(b=>Equals(b.Content,DateTimeStrings.Get("TimePickerAM")))); Flush(window);
                Assert.Equal(new TimeOnly(11,45),picker.SelectedTime);
            }
            picker.SelectedTime=new(1,2); Flush(window);
            Assert.Equal("01",hour.Text); Assert.Equal("02",minute.Text);
        }
        finally {window.Close();}
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Dial_TapAdvancesToMinute_KeyboardSelectsTick_AndDetachCancelsMotion(bool commitPress)
    {
        using var clock = new MotionTestClockScope();
        var delays = new ManualTimeProvider(Dispatcher.UIThread.VerifyAccess);
        var picker = new TimePicker { SelectedTime = new(0, 0), Is24Hour = true, Layout = TimePickerLayout.Vertical };
        var window = Show(picker, delays);
        var dial = picker.GetVisualDescendants().OfType<ClockFace>().Single();
        var point = dial.TranslatePoint(new Point(229, 128), window)!.Value;
        window.MouseDown(point, MouseButton.Left);
        if (commitPress) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
        window.MouseUp(point, MouseButton.Left);
        Flush(window);
        Assert.Equal(3, picker.SelectedTime.Hour);

        // ClockDialNode uses the input mode from the last composition at release.
        clock.SendFrame(clock.Now);
        for (var i = 0; i < 40; i++) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
        Assert.Equal(TimeSelection.Hour, picker.Selection);
        Assert.InRange(MathF.Abs(dial.CurrentAngle), 0, .001f);
        Assert.Equal(commitPress ? 1 : 0, delays.ActiveTimerCount);
        if (!commitPress)
        {
            delays.AdvanceBy(TimeSpan.FromMilliseconds(150));
            Flush(window);
            Assert.Equal(TimeSelection.Hour, picker.Selection);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
            return;
        }

        delays.AdvanceBy(TimeSpan.FromMilliseconds(99));
        Flush(window);
        Assert.Equal(TimeSelection.Hour, picker.Selection);
        delays.AdvanceBy(TimeSpan.FromMilliseconds(1));
        Flush(window);
        Assert.Equal(TimeSelection.Minute, picker.Selection);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
        Flush(window);
        dial.Activate();
        window.KeyPress(Key.Left, RawInputModifiers.None, PhysicalKey.None, null);
        Flush(window);
        Assert.Equal(0, picker.SelectedTime.Minute);
        PressEnter();
        Assert.Equal(0, picker.SelectedTime.Minute); // Switching fields owns PreventUserInput.
        clock.SendFrame(clock.Now);
        clock.AdvanceBy(TimeSpan.FromSeconds(1));
        Flush(window);
        PressEnter();
        Assert.Equal(55, picker.SelectedTime.Minute);
        window.Content = null;
        clock.AdvanceBy(TimeSpan.FromSeconds(1));
        Assert.Equal(0, delays.ActiveTimerCount);
        Assert.Null(window.MotionRoot.Diagnostics.LastError);

        void PressEnter()
        {
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.None, null);
            window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.None, null);
            Flush(window);
        }
    }

    [AvaloniaFact]
    public async Task Dial_ScopeRebuild_ReconnectsSelectorAndReachesItsTarget()
    {
        using var clock = new MotionTestClockScope();
        var picker = new TimePicker { SelectedTime = new(0, 0), Is24Hour = true, Layout = TimePickerLayout.Vertical };
        var reference = new TimePicker { Is24Hour = true, SelectedTime = new(0, 0), Layout = TimePickerLayout.Vertical };
        var window = DialogTests.Show(new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            Children = { picker, reference }
        }, width: 900, height: 640);
        try
        {
            var dial = picker.GetVisualDescendants().OfType<ClockFace>().Single();
            var uninterrupted = reference.GetVisualDescendants().OfType<ClockFace>().Single();
            picker.SelectedTime = reference.SelectedTime = new(3, 0);
            clock.SendFrame(clock.Now);
            clock.AdvanceBy(TimeSpan.FromMilliseconds(32));
            var before = dial.CurrentAngle;
            Assert.InRange(before, -MathF.PI / 2 + .01f, -.01f);

            var old = AnimationScope.Get(dial);
            await old.Diagnostics.EndAsync();
            var replacement = AnimationScope.Get(dial);
            Assert.NotSame(old, replacement);
            Assert.Equal(before, dial.CurrentAngle);
            clock.SendFrame(clock.Now);
            clock.AdvanceBy(TimeSpan.FromMilliseconds(32));
            Assert.NotEqual(before, uninterrupted.CurrentAngle);
            Assert.Equal(uninterrupted.CurrentAngle, dial.CurrentAngle);
            clock.AdvanceBy(TimeSpan.FromSeconds(1));
            Assert.InRange(MathF.Abs(dial.CurrentAngle), 0, .001f);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Dial_DetachCancelsPendingAdvanceToMinute(bool duringDelay)
    {
        using var clock = new MotionTestClockScope();
        var delays = new ManualTimeProvider(Dispatcher.UIThread.VerifyAccess);
        var picker = new TimePicker { SelectedTime = new(0, 0), Is24Hour = true, Layout = TimePickerLayout.Vertical };
        var window = Show(picker, delays);
        try
        {
            var dial = picker.GetVisualDescendants().OfType<ClockFace>().Single();
            var point = dial.TranslatePoint(new Point(229, 128), window)!.Value;
            window.MouseDown(point, MouseButton.Left);
            if (duringDelay) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            window.MouseUp(point, MouseButton.Left);
            Assert.Equal(3, picker.SelectedTime.Hour);
            if (duringDelay)
            {
                clock.SendFrame(clock.Now);
                clock.AdvanceBy(TimeSpan.FromMilliseconds(640));
                Assert.Equal(1, delays.ActiveTimerCount);
            }
            window.Content = null;
            Flush(window);
            Assert.Equal(0, delays.ActiveTimerCount);
            delays.AdvanceBy(TimeSpan.FromMilliseconds(150));
            clock.AdvanceBy(TimeSpan.FromMilliseconds(150));
            Assert.Equal(TimeSelection.Hour, picker.Selection);
            Assert.Equal(0, clock.PendingFrameCount);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void Dial_HourLabels_ShowZeroOnThe24HourOuterRing()
    {
        var picker = new TimePicker { SelectedTime = new(0, 0), Is24Hour = true, Selection = TimeSelection.Hour };
        var window = Show(picker);
        try
        {
            var labels = picker.GetVisualDescendants().OfType<ClockFace>().Single()
                .GetVisualDescendants().OfType<Button>().Select(button => button.Content?.ToString()).ToArray();
            Assert.Equal("0", labels[0]);
            Assert.Equal("12", labels[12]);
            Assert.Contains("23", labels);
            picker.Is24Hour = false; Flush(window);
            labels = picker.GetVisualDescendants().OfType<ClockFace>().Single()
                .GetVisualDescendants().OfType<Button>().Select(button => button.Content?.ToString()).ToArray();
            Assert.Equal(12, labels.Length);
            Assert.Equal("12", labels[0]);
            Assert.DoesNotContain("0", labels);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(true,23,23)]
    [InlineData(false,12,0)]
    public void Scroll_CyclicSelectionAndExternalValueStaySynchronized(bool clock24,int displayHour,int hour)
    {
        using var clock = new MotionTestClockScope();
        var picker=new TimeScroll {Is24Hour=clock24,SelectedTime=new(0,30)};
        var window=Show(picker);
        try
        {
            clock.SendFrame(TimeSpan.Zero);
            var field=Part<ScrollField>(picker,"PART_HourScroll");
            Assert.Equal(clock24 ? 24 : 12, field.State!.ItemCount);
            field.State.SelectedOption=clock24 ? displayHour : displayHour - 1; clock.AdvanceBy(TimeSpan.Zero); Flush(window);
            Assert.Equal(hour,picker.SelectedTime.Hour);
            picker.SelectedTime=new(5,10); clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(window);
            Assert.Equal(clock24 ? 5 : 4,field.State.SelectedOption); Assert.Equal(10,Part<ScrollField>(picker,"PART_MinuteScroll").State!.SelectedOption);
        }
        finally {window.Close();}
    }

    private static Button Day(Control owner,DateOnly date)=>owner.GetVisualDescendants().OfType<Button>().Single(b=>Equals(b.Tag,date));
    private static T Part<T>(Control root,string name) where T:Control=>root.GetVisualDescendants().OfType<T>().Single(c=>c.Name==name);
    private static void Invoke(Button button)=>Assert.IsAssignableFrom<IInvokeProvider>(ControlAutomationPeer.CreatePeerForElement(button)).Invoke();
    private static void Flush(Window window){Dispatcher.UIThread.RunJobs();window.UpdateLayout();}
    private static MotionTestWindow Show(Control control, TimeProvider? delays = null)
    {
        var window = new MotionTestWindow(delays ?? TimeProvider.System) { Width = 700, Height = 700 };
        window.Styles.Add(new Avalonia.Themes.Fluent.FluentTheme());
        window.Styles.Add(new MaterialTheme());
        control.HorizontalAlignment=HorizontalAlignment.Left; control.VerticalAlignment=VerticalAlignment.Top;
        window.Content=control;window.Show();Flush(window);return window;
    }
}
