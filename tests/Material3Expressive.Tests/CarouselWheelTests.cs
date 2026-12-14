using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using ComposeAnimation;
using ComposeAnimation.TestSupport;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Interaction;
using Material3Expressive.Foundation.Input;
using Material3Expressive.Styles;
using Xunit;

namespace Material3Expressive.Tests;

public class CarouselWheelTests
{
    [AvaloniaTheory]
    [InlineData(CarouselVariant.MultiBrowse, false)]
    [InlineData(CarouselVariant.MultiBrowse, true)]
    [InlineData(CarouselVariant.CenteredHero, false)]
    [InlineData(CarouselVariant.CenteredHero, true)]
    [InlineData(CarouselVariant.Uncontained, false)]
    [InlineData(CarouselVariant.Uncontained, true)]
    public void HorizontalWheel_AnimatesThenUsesVariantFlingWithoutDragInteractions(CarouselVariant variant, bool rtl)
    {
        using var host = new WheelHost(variant, rtl);
        var carousel = host.Carousel;
        var source = new HorizontalCarousel();
        carousel.Bind(HorizontalCarousel.ScrollOffsetProperty, new Avalonia.Data.Binding(nameof(HorizontalCarousel.ScrollOffset))
        { Source = source, Mode = Avalonia.Data.BindingMode.TwoWay });
        carousel.ScrollToItem(2); host.Flush();
        var initial = carousel.ScrollOffset;
        var events = new List<MaterialInteractionEvent>();
        carousel.InteractionSource.Interaction += events.Add;
        host.Wheel(-12);
        Assert.True(carousel.IsScrollInProgress);
        Assert.InRange(carousel.ScrollOffset - initial, 5.9, 6.1);
        host.Advance(150);
        Assert.False(carousel.IsScrollInProgress);
        Assert.True(carousel.ScrollOffset > initial);
        if (variant != CarouselVariant.Uncontained) Assert.InRange(Math.Abs(carousel.CurrentItemOffsetFraction), 0, .0001);
        Assert.Empty(events);
        Assert.Equal(carousel.ScrollOffset, source.ScrollOffset);
        source.ScrollOffset = initial; host.Flush();
        Assert.Equal(initial, carousel.ScrollOffset);
        Assert.Equal(0, host.Time.ActiveTimerCount);
    }

    [AvaloniaFact]
    public async Task ScopeRebuildPreservesWheelBatchAndSnapTarget()
    {
        var uninterrupted = await Finish(rebuild: false);
        Assert.True(uninterrupted > 6);
        Assert.Equal(uninterrupted, await Finish(rebuild: true));

        static async Task<double> Finish(bool rebuild)
        {
            using var host = new WheelHost(CarouselVariant.MultiBrowse, rtl: false);
            host.Wheel(-12);
            var carousel = host.Carousel;
            Assert.True(carousel.IsScrollInProgress);
            if (rebuild) await AnimationScope.Get(carousel).Diagnostics.EndAsync();
            host.Advance(150);
            Assert.False(carousel.IsScrollInProgress);
            Assert.Equal(0, host.Time.ActiveTimerCount);
            return carousel.ScrollOffset;
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Wheel_RejectsOrthogonalDisabledAndOutwardBoundaryInput(bool rtl)
    {
        using var host = new WheelHost(CarouselVariant.MultiBrowse, rtl);
        var carousel = host.Carousel;
        var unhandled = 0;
        host.Window.AddHandler(Avalonia.Input.InputElement.PointerWheelChangedEvent, (_, _) => unhandled++);
        host.Wheel(3); // outward at the start
        Assert.Equal(1, unhandled);
        host.Window.MouseWheel(new Point(160, 60), new Vector(0, -3), RawInputModifiers.None);
        Assert.Equal(2, unhandled);
        carousel.UserScrollEnabled = false; host.Wheel(-3);
        Assert.Equal(3, unhandled);
        Assert.Equal(0, carousel.ScrollOffset);
        carousel.UserScrollEnabled = true; carousel.ScrollToItem(7); host.Flush();
        var end = carousel.ScrollOffset; host.Wheel(-3);
        Assert.Equal(4, unhandled);
        Assert.Equal(end, carousel.ScrollOffset);
        Assert.False(carousel.IsScrollInProgress);
    }

    [AvaloniaFact]
    public void NavigationAndDetach_CancelWheelWithoutLateFlingAndReceiverAcceptsNextInput()
    {
        using var host = new WheelHost(CarouselVariant.MultiBrowse, false);
        var carousel = host.Carousel;
        host.Wheel(-.1);
        Assert.True(host.Time.ActiveTimerCount > 0);
        carousel.ScrollToItem(3); host.Advance(100);
        Assert.Equal(3, carousel.CurrentItem); Assert.False(carousel.IsScrollInProgress);
        Assert.Equal(0, host.Time.ActiveTimerCount);
        host.Wheel(-.1);
        carousel.ScrollToItem(1);
        // Queue before cancellation continuations complete, as with state-driven navigation.
        host.Wheel(-12); host.Advance(100);
        Assert.True(carousel.CurrentItem > 1); Assert.False(carousel.IsScrollInProgress);
        host.Wheel(-.1);
        host.Window.Content = null; host.Flush(); host.Advance(100);
        Assert.False(carousel.IsScrollInProgress); Assert.Equal(0, host.Time.ActiveTimerCount);
        host.Window.Content = carousel; host.Flush(); carousel.ScrollToItem(0); host.Flush();
        host.Wheel(-12); host.Advance(100);
        Assert.True(carousel.ScrollOffset > 0); Assert.False(carousel.IsScrollInProgress);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void WheelMetadataIsInheritedAndKeepsFirstSmoothingChoiceUntilIdle(bool rtl)
    {
        using var host = new WheelHost(CarouselVariant.Uncontained, rtl);
        var settings = new WheelScrollSettings(ByPage: true, Smooth: false);
        MaterialScrollInput.SetWheelSettingsProvider(host.Window, _ => settings);
        host.Wheel(-.25);
        Assert.Equal(80, host.Carousel.ScrollOffset);
        settings = settings with { Smooth = true, Amount = 2 };
        host.Wheel(-.125);
        host.Flush();
        Assert.Equal(160, host.Carousel.ScrollOffset);
        // Neither queued burst should need a timer tick to resume on the UI dispatcher.
        host.Wheel(-.0625);
        host.Wheel(-.0625);
        host.Flush();
        Assert.Equal(240, host.Carousel.ScrollOffset);
        Assert.True(host.Carousel.IsScrollInProgress);
        host.Advance(150);
        Assert.False(host.Carousel.IsScrollInProgress);
        host.Carousel.ScrollToItem(0);
        host.Flush();
        host.Wheel(-.25);
        Assert.Equal(6, host.Carousel.ScrollOffset);
        host.Carousel.UserScrollEnabled = false;
        host.Advance(40);
        Assert.Equal(6, host.Carousel.ScrollOffset);
        Assert.False(host.Carousel.IsScrollInProgress);
        Assert.Equal(0, host.Time.ActiveTimerCount);
    }

    [AvaloniaFact]
    public void SubpixelWheelBatchNeverStartsAMutationOrSettlesAnOffGridCarousel()
    {
        using var host = new WheelHost(CarouselVariant.MultiBrowse, false);
        var carousel = host.Carousel;
        carousel.DispatchRawDelta(27);
        host.Flush();
        var offset = carousel.ScrollOffset;
        Assert.True(offset > 0);
        var started = false;
        carousel.PropertyChanged += (_, e) =>
        {
            if (e.Property == HorizontalCarousel.IsScrollInProgressProperty && carousel.IsScrollInProgress) started = true;
        };
        MaterialScrollInput.SetWheelSettingsProvider(carousel, _ => new(ByPage: true));
        host.Wheel(-.001);
        host.Advance(50);
        Assert.False(started);
        Assert.Equal(offset, carousel.ScrollOffset);
    }

    [Fact]
    public void DesktopWheelUnitsPrecisionAndDominantAxisMatchCore()
    {
        var page = MaterialScrollInput.FromWindowsUnits(uint.MaxValue);
        Assert.True(page.ByPage);
        Assert.Equal(1u, page.Amount);
        Assert.Equal(3u, MaterialScrollInput.FromWindowsUnits(3).Amount);
        Assert.Equal(0, ScrollInput.WheelDelta(new(0, 1), new(300, 150), 2, true, new(Amount: 0)));
        Assert.Equal(0, ScrollInput.WheelDelta(new(.5, -1), new(300, 150), 2, false, page));
        Assert.Equal(300, ScrollInput.WheelDelta(new(.5, -1), new(300, 150), 2, true, page));
        var freeWheel = new WheelScrollSettings(WheelRotation: -1);
        Assert.False(freeWheel.ApplyImmediately(-.5, windows: true));
        Assert.True(freeWheel.ApplyImmediately(-.5, windows: false));
        Assert.False(freeWheel.ApplyImmediately(-.9995, windows: false));
        Assert.False(new WheelScrollSettings().ApplyImmediately(-.5, windows: false));
        if (OperatingSystem.IsWindows())
        {
            _ = MaterialScrollInput.WindowsSettings(horizontal: false);
            _ = MaterialScrollInput.WindowsSettings(horizontal: true);
        }
    }

    [AvaloniaFact]
    public void PanKeepsUserPriorityThroughPausesAndCancelsWithoutSnapping()
    {
        using var host = new WheelHost(CarouselVariant.MultiBrowse, false);
        var carousel = host.Carousel;
        var id = ScrollGestureEventArgs.GetNextFreeId();
        Assert.False(MaterialScrollInput.RaisePan(carousel, id, PanPhase.Begin, new(default, 1)));
        Assert.False(MaterialScrollInput.RaisePan(carousel, id, PanPhase.Update, new(new(2, 4), 2)));
        Assert.False(carousel.IsScrollInProgress);
        Assert.True(MaterialScrollInput.RaisePan(carousel, id, PanPhase.Update,
            new(new(20, 0), 24), [new(new(6, 0), 8), new(new(10, 0), 16)]));
        host.Flush();
        Assert.Equal(36, carousel.ScrollOffset);
        host.Advance(10);
        Assert.True(carousel.IsScrollInProgress);
        Assert.Equal(0, host.Time.ActiveTimerCount);
        Assert.True(carousel.ScrollToItemAsync(2).IsCanceled);
        Assert.True(MaterialScrollInput.RaisePan(carousel, id, PanPhase.Cancel, new(default, 200)));
        host.Advance(20);
        Assert.False(carousel.IsScrollInProgress);
        Assert.Equal(36, carousel.ScrollOffset);
        Assert.False(MaterialScrollInput.RaisePan(carousel, id, PanPhase.End, new(new(20, 0), 220)));
        Assert.Equal(36, carousel.ScrollOffset);
    }

    private sealed class WheelHost : IDisposable
    {
        private readonly ManualFrameSource _frames = new(Dispatcher.UIThread.VerifyAccess);
        internal ManualTimeProvider Time { get; } = new(Dispatcher.UIThread.VerifyAccess);
        internal AnimationTestWindow Window { get; }
        internal HorizontalCarousel Carousel { get; }
        private readonly bool _rtl;
        internal WheelHost(CarouselVariant variant, bool rtl)
        {
            _rtl = rtl;
            Window = new(_frames, Time) { Width = 400, Height = 180 };
            Window.Styles.Add(new MaterialTheme());
            Carousel = new() { Width = 320, Height = 120, ItemWidth = 160, ItemSpacing = 8, Variant = variant,
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
                FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
            for (var i = 0; i < 8; i++) Carousel.Items.Add(new CarouselItem { Background = Brushes.Coral });
            Window.Content = Carousel; Window.Show(); Flush();
            using (Window.CaptureRenderedFrame()) { }
            _frames.SendFrame(TimeSpan.Zero); Flush();
        }
        internal void Wheel(double x) => Window.MouseWheel(new Point(160, 60), new Vector(_rtl ? -x : x, 0), RawInputModifiers.None);
        internal void Flush() { Dispatcher.UIThread.RunJobs(); Window.UpdateLayout(); Dispatcher.UIThread.RunJobs(); }
        internal void Advance(int count)
        {
            for (var i = 0; i < count; i++)
            {
                Time.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush();
                _frames.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush();
            }
        }
        public void Dispose() { Window.Close(); Flush(); _frames.Dispose(); }
    }
}
