using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Tokens;
using Xunit;
using DatePicker = Material3Expressive.Components.DatePicker;

namespace Material3Expressive.Tests;

public class DatePickerHeaderContentTests
{
    [AvaloniaFact]
    public void DefaultRangeLabelsShareMaterialMetricsAndObserveTheMonthSubheadColor()
    {
        using var clock = new MotionTestClockScope();
        var picker = new DateRangePicker { DisplayedMonth = new(2024, 2, 1) };
        var color = MaterialTokens.Comp.DatePickerModal.RangeSelectionMonthSubheadColor;
        picker.Resources[color] = Colors.Teal;
        var window = Show(picker);
        try
        {
            var labels = picker.GetVisualDescendants().OfType<TextBlock>().ToArray();
            var title = Assert.Single(labels.OfType<DateRangePickerTitle>());
            Assert.False(title.UseNativeLineMetrics);
            var months = labels.OfType<DateRangeMonthHeading>().ToArray();
            Assert.NotEmpty(months);
            var list = Assert.Single(picker.GetVisualDescendants().OfType<DateRangeMonthList>());
            Assert.Equal(12, list.TranslatePoint(default, picker)!.Value.X);
            Assert.Equal(36, months[0].TranslatePoint(default, picker)!.Value.X);
            Assert.Equal(picker.Bounds.Width - 24, list.Bounds.Width);
            Assert.All(months, month => Assert.Equal(Colors.Teal, Assert.IsAssignableFrom<ISolidColorBrush>(month.Foreground).Color));
            var firstDay = picker.GetVisualDescendants().OfType<DateCellButton>().First();
            var day = Assert.Single(firstDay.GetVisualDescendants().OfType<MaterialTextBlock>());
            Assert.Equal(firstDay.Content, day.Text);
            picker.Resources[color] = Colors.Purple;
            picker.Resources[MaterialTokens.Comp.DatePickerModal.CalendarHorizontalPadding] = new Thickness(8, 0);
            Flush(window);
            Assert.Equal(32, months[0].TranslatePoint(default, picker)!.Value.X);
            Assert.Equal(picker.Bounds.Width - 16, list.Bounds.Width);
            Assert.All(months, month => Assert.Equal(Colors.Purple, Assert.IsAssignableFrom<ISolidColorBrush>(month.Foreground).Color));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("ar-EG", "السبت، ١٠ فبراير ٢٠٢٤")]
    [InlineData("th-TH", "วันเสาร์ที่ 10 กุมภาพันธ์ ค.ศ. 2024")]
    public void SelectedDateAndDayButtonExposeTheDesktopFullDate(string locale, string expected)
    {
        using var clock = new MotionTestClockScope();
        var date = new DateOnly(2024, 2, 10);
        var picker = new DatePicker { Culture = CultureInfo.GetCultureInfo(locale), SelectedDate = date, DisplayedMonth = date };
        var window = Show(picker);
        try
        {
            var headline = picker.GetVisualDescendants().OfType<DatePickerHeadline>().Single();
            var button = picker.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Tag, date));
            Assert.Contains(expected, AutomationProperties.GetName(headline));
            Assert.Equal(expected, AutomationProperties.GetName(button));
            picker.DateFormatter = new Formatter(); Flush(window);
            Assert.Contains("D10", AutomationProperties.GetName(headline));
            Assert.Equal("D10", AutomationProperties.GetName(button));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("en-US", "Feb 10, 2024")]
    [InlineData("en-GB", "10 Feb 2024")]
    [InlineData("fr-FR", "10 févr. 2024")]
    [InlineData("zh-CN", "2024年2月10日")]
    [InlineData("ja-JP", "2024/02/10")]
    [InlineData("ar-EG", "١٠\u200f/٠٢\u200f/٢٠٢٤")]
    [InlineData("ar-EG-u-nu-latn", "10\u200f/02\u200f/2024")]
    [InlineData("en-US-u-nu-arab", "Feb ١٠, ٢٠٢٤")]
    [InlineData("en-US-u-nu-mathbold", "Feb 10, 2024")]
    [InlineData("fa-IR", "۱۰ فوریه ۲۰۲۴")]
    [InlineData("th-TH", "10 ก.พ. 2024")]
    public void DefaultHeadlinesFollowCultureAndRestoreAfterCustomFormatting(string locale, string expected)
    {
        using var clock = new MotionTestClockScope();
        var date = new DateOnly(2024, 2, 10);
        var single = new DatePickerHeadline { SelectedDate = date };
        var pair = new DateRangePickerHeadline { SelectedRange = new(date, date) };
        var window = Show(new StackPanel { Children = { single, pair } });
        try
        {
            single.Culture = pair.Culture = CultureInfo.GetCultureInfo(locale);
            Flush(window);
            Assert.Equal(expected, single.Text);
            Assert.Equal(new[] { expected, "-", expected }, Texts(pair));
            single.DateFormatter = pair.DateFormatter = new Formatter();
            single.Culture = pair.Culture = CultureInfo.GetCultureInfo("de-DE");
            Flush(window);
            Assert.Equal("V10", single.Text);
            Assert.Equal(new[] { "V10", "-", "V10" }, Texts(pair));
            single.DateFormatter = pair.DateFormatter = null;
            Flush(window);
            Assert.Equal("10.02.2024", single.Text);
            Assert.Equal(new[] { "10.02.2024", "-", "10.02.2024" }, Texts(pair));
            single.SelectedDate = null;
            pair.SelectedRange = new(date, null);
            Flush(window);
            Assert.Equal(DateTimeStrings.Get("DatePickerHeadline", single.Culture), single.Text);
            Assert.Equal(new[] { "10.02.2024", "-", DateTimeStrings.Get("DateRangePickerEndHeadline", pair.Culture) }, Texts(pair));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void RangeRowClampsSpacingWhenAnEarlierSlotExhaustsTheWidth()
    {
        var row = new DateRangeHeadlinePanel { Children = {
            new Border { Width = 100, Height = 10 }, new Border { Width = 0, Height = 10 }, new Border { Width = 0, Height = 10 } } };
        row.Measure(new Size(20, 20));
        row.Arrange(new Rect(0, 0, 20, 20));
        Assert.Equal(20, row.Children[1].Bounds.X);
        Assert.Equal(20, row.Children[2].Bounds.X);
    }
    [AvaloniaTheory]
    [InlineData(false, false)] [InlineData(false, true)]
    [InlineData(true, false)] [InlineData(true, true)]
    public void StandaloneTitlesAndHeadlinesFollowModeCultureAndSelection(bool range, bool input)
    {
        using var clock = new MotionTestClockScope();
        var culture = CultureInfo.GetCultureInfo("en-US");
        var title = range ? new DateRangePickerTitle() : new DatePickerTitle();
        Control headline = range ? new DateRangePickerHeadline() : new DatePickerHeadline();
        var panel = new StackPanel { Children = { title, headline } };
        title.Culture = culture;
        title.DisplayMode = input ? DatePickerDisplayMode.Input : DatePickerDisplayMode.Picker;
        headline.SetValue(DatePicker.CultureProperty, culture);
        headline.SetValue(DatePicker.DisplayModeProperty, title.DisplayMode);
        var window = Show(panel);
        try
        {
            Assert.Equal(DateTimeStrings.Get(input ? range ? "DateRangeInputTitle" : "DateInputTitle" :
                range ? "DateRangePickerTitle" : "DatePickerTitle", culture), title.Text);
            Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(headline));
            Assert.Contains(DateTimeStrings.Get(input ? "DateInputNoInputDescription" : "DatePickerNoSelectionDescription", culture), AutomationProperties.GetName(headline));
            if (headline is DateRangePickerHeadline pair)
            {
                Assert.Equal(new[] { "Start date", "-", "End date" }, Texts(pair));
                pair.DateFormatter = new Formatter();
                pair.SelectedRange = new(null, new(2024, 2, 20));
                Flush(window);
                Assert.Equal(new[] { "Start date", "-", "V20" }, Texts(pair));
                Assert.Empty(ControlAutomationPeer.CreatePeerForElement(pair)!.GetChildren());
            }
            else
            {
                var single = (DatePickerHeadline)headline;
                Assert.Equal(1, single.MaxLines);
                single.DateFormatter = new Formatter(); single.SelectedDate = new(2024, 2, 10);
                Flush(window); Assert.Equal("V10", single.Text);
                Assert.Contains("D10", AutomationProperties.GetName(single));
            }
            title.Culture = CultureInfo.GetCultureInfo("de-DE");
            headline.SetValue(DatePicker.CultureProperty, title.Culture);
            Flush(window);
            Assert.Equal(DateTimeStrings.Get(input ? range ? "DateRangeInputTitle" : "DateInputTitle" :
                range ? "DateRangePickerTitle" : "DatePickerTitle", title.Culture), title.Text);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)] [InlineData(true)]
    public void RangeHeadlineUsesThreeSlotsWithFourDipSpacingAndMergedSemantics(bool rtl)
    {
        using var clock = new MotionTestClockScope();
        var headline = new DateRangePickerHeadline { Culture = CultureInfo.GetCultureInfo("en-US"),
            SelectedRange = new(new(2024, 2, 10), new(2024, 2, 20)), DateFormatter = new Formatter(),
            Foreground = Brushes.Red, FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
        var window = Show(headline);
        try
        {
            var texts = headline.GetVisualDescendants().OfType<TextBlock>().ToArray();
            Assert.Equal(new[] { "V10", "-", "V20" }, texts.Select(t => t.Text));
            Assert.All(texts, text => Assert.Equal(Colors.Red, ((ISolidColorBrush)text.Foreground!).Color));
            var positions = texts.Select(t => t.TranslatePoint(default, window)!.Value.X).ToArray();
            Assert.Equal(4, rtl ? positions[0] - positions[1] - texts[1].Bounds.Width : positions[1] - positions[0] - texts[0].Bounds.Width);
            Assert.Equal("Start date: D10, End date: D20", AutomationProperties.GetName(headline));
            headline.DateFormatter = new Formatter(empty: true); Flush(window);
            Assert.Equal(new[] { "", "-", "" }, Texts(headline));
            headline.DateFormatter = new Formatter(nullResult: true); Flush(window);
            Assert.Equal(new[] { "Start date", "-", "End date" }, Texts(headline));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)] [InlineData(true)]
    public void DefaultPickerReusesPublicContentAndPreservesCustomTemplateData(bool range)
    {
        using var clock = new MotionTestClockScope();
        TemplatedControl picker = range ? new DateRangePicker { SelectedRange = new(new(2024, 2, 10), new(2024, 2, 20)) }
            : new DatePicker { SelectedDate = new(2024, 2, 10) };
        picker.SetValue(DatePicker.CultureProperty, CultureInfo.GetCultureInfo("en-US"));
        picker.SetValue(DatePicker.DateFormatterProperty, new Formatter());
        var window = Show(picker);
        try
        {
            var title = picker.GetVisualDescendants().OfType<ContentPresenter>().Single(p => p.Name == "PART_Title");
            var headline = picker.GetVisualDescendants().OfType<ContentPresenter>().Single(p => p.Name == "PART_Headline");
            Assert.IsAssignableFrom<DatePickerTitle>(title.Content);
            var original = headline.Content;
            Assert.True(range ? original is DateRangePickerHeadline : original is DatePickerHeadline);
            picker.SetValue(DatePicker.HeadlineTemplateProperty, new FuncDataTemplate<object?>((value, _) => new TextBlock { Text = $"Template:{value}" }));
            Flush(window);
            Assert.Equal(range ? "V10 – V20" : "V10", headline.Content);
            Assert.Null(AutomationProperties.GetName(headline));
            picker.SetValue(DatePicker.HeadlineProperty, "Application headline"); Flush(window);
            Assert.Equal("Application headline", headline.Content);
            picker.ClearValue(DatePicker.HeadlineProperty);
            picker.ClearValue(DatePicker.HeadlineTemplateProperty); Flush(window);
            Assert.Same(original, headline.Content);
            Assert.NotNull(AutomationProperties.GetName(headline));
        }
        finally { window.Close(); }
    }

    private sealed class Formatter(bool empty = false, bool nullResult = false) : IDatePickerFormatter
    {
        public string? FormatMonthYear(DateOnly? date, CultureInfo culture) => date?.ToString("Y", culture);
        public string? FormatDate(DateOnly? date, CultureInfo culture, bool forContentDescription = false) =>
            nullResult || date is null ? null : empty ? "" : $"{(forContentDescription ? "D" : "V")}{date.Value.Day}";
    }
    private static string?[] Texts(Control control) => control.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text).ToArray();
    private static MotionTestWindow Show(Control content)
    {
        var window = new MotionTestWindow { Width = 500, Height = 600 };
        window.Styles.Add(new Material3Expressive.Styles.MaterialTheme());
        window.Content = content; window.Show(); Flush(window); return window;
    }
    private static void Flush(Window window) { Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
}
