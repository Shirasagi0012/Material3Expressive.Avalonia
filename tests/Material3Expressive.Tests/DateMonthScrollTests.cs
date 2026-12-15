using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ComposeAnimation;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Input;
using Material3Expressive.Styles;
using Xunit;
using DatePicker = Material3Expressive.Components.DatePicker;
using Material3Expressive.TestSupport;

namespace Material3Expressive.Tests;

public class DateMonthScrollTests
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void PartiallyVisibleMonthsShareTheViewportInsetWithTheWeekdays(bool rtl)
    {
        using var clock = new MotionTestClockScope();
        var (window, picker, strip) = Show(rtl);
        try
        {
            picker.Width = 360;
            Flush(window);
            strip.Consume(120);
            Flush(window);
            Assert.Equal(2, strip.Children.Count);
            var weekdays = picker.GetVisualDescendants().OfType<DateWeekdayRow>().Single();
            Check(336);
            picker.Resources[Tokens.MaterialTokens.Comp.DatePickerModal.CalendarHorizontalPadding] = new Thickness(8, 0);
            Flush(window);
            Check(344);

            void Check(double width)
            {
                Assert.Equal(width, weekdays.Bounds.Width);
                Assert.Equal(width, strip.Bounds.Width);
                Assert.All(strip.Children, page => Assert.Equal(width, page.Bounds.Width));
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false, false, 1)]
    [InlineData(true, false, 1)]
    [InlineData(false, true, 1)]
    [InlineData(true, true, 1)]
    [InlineData(false, false, 4)]
    [InlineData(true, false, 4)]
    [InlineData(false, true, 4)]
    [InlineData(true, true, 4)]
    public void TouchOverDayButtons_DragsContinuously_AndUsesReleaseVelocity(bool rtl, bool slow, double density)
    {
        using var clock = new MotionTestClockScope();
        var (window, picker, strip) = Show(rtl, density);
        try
        {
            for (var i = 0; i < 40; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(window); }
            Assert.Equal(rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, strip.FlowDirection);
            using (window.CaptureRenderedFrame()) { }
            using var touch = new HeadlessTouchInput(window);
            var day = picker.GetVisualDescendants().OfType<Button>().Single(button => Equals(button.Tag, new DateOnly(2024, 2, 7)));
            var origin = day.TranslatePoint(new Point(day.Bounds.Width / 2, day.Bounds.Height / 2), window)!.Value;
            Send(100, RawPointerEventType.TouchBegin, 0);
            Send(116, RawPointerEventType.TouchUpdate, 10);
            Send(132, RawPointerEventType.TouchUpdate, 36);
            Send(148, RawPointerEventType.TouchUpdate, 80);
            Send(164, RawPointerEventType.TouchUpdate, 120);
            Assert.InRange(strip.ScrollOffset, 101.9, 102.1);
            Send(slow ? 244UL : 180UL, RawPointerEventType.TouchEnd, 120);
            for (var i = 0; i < 70; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(window); }
            Assert.Equal(new DateOnly(2024, slow ? 2 : 3, 1), picker.DisplayedMonth);
            Assert.Equal(0, strip.ScrollOffset);
            Assert.Null(picker.SelectedDate); // Taking the drag cancels the pressed day's click.
            void Send(ulong time, RawPointerEventType type, double distance)
            {
                touch.Send(time, type, origin + new Vector(rtl ? distance : -distance, 0));
                clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                Flush(window);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(.25, 0, false)]
    [InlineData(.5, 0, true)]
    [InlineData(.75, 0, true)]
    [InlineData(.25, 400, true)]
    [InlineData(.75, -400, false)]
    [InlineData(.25, 399, false)]
    public void Release_SnapsToVisibleMonth_WithVelocityThreshold(double fraction, float velocity, bool next)
    {
        using var clock = new MotionTestClockScope();
        var (window,picker,strip)=Show();
        try
        {
            var width=(float)strip.Bounds.Width;
            strip.Consume(width*(float)fraction); Flush(window);
            Assert.Equal(new DateOnly(2024,2,1),picker.DisplayedMonth);
            Assert.Equal(2,strip.Children.Count);
            var motion=strip.SettleAsync(velocity); clock.Track(motion);
            for(var i=0;i<70;i++){clock.AdvanceBy(TimeSpan.FromMilliseconds(16));Flush(window);}
            Assert.True(motion.IsCompletedSuccessfully);
            Assert.Equal(new DateOnly(2024,next?3:2,1),picker.DisplayedMonth);
            Assert.Equal(0,strip.ScrollOffset);
            Assert.Single(strip.Children);
        }
        finally {window.Close();}
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Animation_UpdatesFirstVisibleMonth_Interrupts_AndStopsAtYearBoundary(bool rebuild)
    {
        using var clock = new MotionTestClockScope();
        var (window,picker,strip)=Show();
        try
        {
            clock.Track(strip.AnimateToAsync(new(2024,3,1)));
            for(var i=0;i<5;i++){clock.AdvanceBy(TimeSpan.FromMilliseconds(16));Flush(window);}
            Assert.True(strip.IsScrollInProgress);
            Assert.True(strip.ScrollOffset>0);
            Assert.Equal(new DateOnly(2024,2,1),picker.DisplayedMonth);
            clock.Track(strip.AnimateToAsync(new(2024,1,1)));
            if (rebuild) await AnimationScope.Get(strip).Diagnostics.EndAsync();
            for(var i=0;i<70;i++){clock.AdvanceBy(TimeSpan.FromMilliseconds(16));Flush(window);}
            Assert.Equal(new DateOnly(2024,1,1),picker.DisplayedMonth);
            Assert.Equal(0,strip.Consume(-100));
            Assert.False(strip.CanScrollPrevious);
            strip.Consume(40); Flush(window);
            Assert.True(strip.CanScrollPrevious);
            var previous = picker.GetVisualDescendants().OfType<Button>().Single(button =>
                AutomationProperties.GetName(button) == "Change to previous month");
            Assert.False(previous.IsEnabled);
            Assert.Equal(-40, strip.Consume(-40));
            picker.DisplayedMonth=new(2024,12,1);Flush(window);
            Assert.Equal(0,strip.Consume(100));
            Assert.False(strip.CanScrollNext);
        }
        finally {window.Close();}
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void PanMonthStripUsesPhysicalDirectionAndSnapsAtExplicitEnd(bool rtl)
    {
        using var clock = new MotionTestClockScope();
        var (window, picker, strip) = Show(rtl, 2);
        try
        {
            clock.SendFrame(TimeSpan.Zero);
            var amount = strip.Bounds.Width * .75;
            Assert.True(MaterialScrollInput.RaisePan(strip, 4, PanPhase.Update, new(new(rtl ? -amount : amount, 0), 10)));
            Assert.InRange(strip.ScrollOffset, amount - .5, amount + .5);
            Assert.True(MaterialScrollInput.RaisePan(strip, 4, PanPhase.End, new(default, 120)));
            for (var i = 0; i < 70; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(window); }
            Assert.Equal(new DateOnly(2024, 3, 1), picker.DisplayedMonth);
            Assert.Equal(0, strip.ScrollOffset);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void DesktopMouseDragAndVerticalWheel_DoNotTurnMonths_ExternalMonthStillJumps()
    {
        var (window,picker,strip)=Show();
        try
        {
            var origin=strip.TranslatePoint(new Point(220,100),window)!.Value;
            window.MouseDown(origin,MouseButton.Left);
            window.MouseMove(origin-new Vector(130,0));
            window.MouseUp(origin-new Vector(130,0),MouseButton.Left);
            window.MouseWheel(origin,new Vector(0,-3));Flush(window);
            Assert.Equal(new DateOnly(2024,2,1),picker.DisplayedMonth);
            Assert.Equal(0,strip.ScrollOffset);
            picker.DisplayedMonth=new(2024,8,1);Flush(window);
            Assert.Equal(new DateOnly(2024,8,1),strip.FirstVisibleMonth);
            Assert.Single(strip.Children);
        }
        finally {window.Close();}
    }

    [AvaloniaFact]
    public void Detach_CancelsMonthAnimation_AndReattachRemainsUsable()
    {
        using var clock = new MotionTestClockScope();
        var (window,picker,strip)=Show();
        clock.Track(strip.AnimateToAsync(new(2024,3,1)));
        clock.AdvanceBy(TimeSpan.FromMilliseconds(16));Flush(window);
        window.Content=null;Flush(window);
        var stopped=picker.DisplayedMonth;
        for(var i=0;i<20;i++)clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
        Assert.Equal(stopped,picker.DisplayedMonth);
        Assert.False(strip.IsScrollInProgress);
        window.Content=picker;Flush(window);
        picker.DisplayedMonth=new(2024,7,1);Flush(window);
        Assert.Equal(new DateOnly(2024,7,1),strip.FirstVisibleMonth);
    }

    private static (MotionTestWindow,DatePicker,DateMonthStrip) Show(bool rtl = false, double density = 1)
    {
        var picker=new DatePicker { MinYear=2024,MaxYear=2024,DisplayedMonth=new(2024,2,1),Culture=CultureInfo.GetCultureInfo("en-US"),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top };
        var window=new MotionTestWindow { Width=500,Height=700, FlowDirection=rtl?FlowDirection.RightToLeft:FlowDirection.LeftToRight };
        window.Styles.Add(new Avalonia.Themes.Fluent.FluentTheme());
        window.Styles.Add(new MaterialTheme());
        window.Content=picker;window.SetRenderScaling(density);window.Show();Flush(window);
        return(window,picker,picker.GetVisualDescendants().OfType<DateMonthStrip>().Single());
    }
    private static void Flush(Window window){Dispatcher.UIThread.RunJobs();window.UpdateLayout();}
}
