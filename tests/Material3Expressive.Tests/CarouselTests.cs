using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Headless.XUnit;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ComposeAnimation;
using ComposeAnimation.Runtime;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Interaction;
using Xunit;
using Material3Expressive.TestSupport;

namespace Material3Expressive.Tests;

public class CarouselTests
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void RawDeltaAccumulatesFractionsAndReturnsBoundedConsumption(bool rtl)
    {
        var carousel = Create(CarouselVariant.Uncontained);
        carousel.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        carousel.UserScrollEnabled = false;
        var window = DialogTests.Show(carousel);
        try
        {
            Assert.Equal(0, carousel.DispatchRawDelta(-12));
            Assert.Equal(.25, carousel.DispatchRawDelta(.25));
            Assert.Equal(0, carousel.ScrollOffset);
            Assert.Equal(.25, carousel.DispatchRawDelta(.25));
            Assert.Equal(1, carousel.ScrollOffset);
            Assert.False(carousel.IsScrollInProgress);
            var maximum = carousel.MaximumScrollOffset;
            // The absolute pager range includes the last item's snap position.
            var absoluteEnd = maximum + 212;
            Assert.Equal(absoluteEnd - 1, carousel.DispatchRawDelta(3_000_000_000));
            Assert.Equal(maximum, carousel.ScrollOffset);
            Assert.Equal(-absoluteEnd, carousel.DispatchRawDelta(-3_000_000_000));
            Assert.Equal(0, carousel.ScrollOffset);
            Assert.Equal(0, carousel.CurrentItem);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void DistanceScrollReturnsConsumptionAndCancelsOnlyTheReplacedOwner()
    {
        using var clock = new MotionTestClockScope();
        var carousel = Create(CarouselVariant.MultiBrowse);
        carousel.UserScrollEnabled = false;
        var window = DialogTests.Show(carousel);
        try
        {
            var instant = carousel.ScrollByAsync(70.25);
            Assert.True(instant.IsCompletedSuccessfully);
            Assert.Equal(70.25, instant.Result);
            Assert.False(carousel.IsScrollInProgress);
            using var cancellation = new CancellationTokenSource();
            var first = carousel.AnimateScrollByAsync(240, cancellationToken: cancellation.Token);
            for (var i = 0; i < 4; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(window); }
            Assert.InRange(carousel.ScrollOffset, 71, 310);
            var before = carousel.ScrollOffset;
            var second = carousel.AnimateScrollByAsync(-32.5);
            cancellation.Cancel();
            for (var i = 0; i < 100; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(window); }
            Assert.True(first.IsCanceled);
            Assert.True(second.IsCompletedSuccessfully);
            Assert.Equal(-32.5, second.Result);
            Assert.InRange(carousel.ScrollOffset, before - 33, before - 32);
            var toStart = carousel.ScrollByAsync(-10_000);
            Assert.True(toStart.IsCompletedSuccessfully);
            Assert.InRange(toStart.Result, -310, -1);
            Assert.Equal(0, carousel.ScrollOffset);
            var pending = carousel.AnimateScrollByAsync(200);
            window.Content = null; Flush(window);
            Assert.True(pending.IsCanceled);
            Assert.False(carousel.IsScrollInProgress);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void StopScrollFreezesTheCurrentAnimationAndAllowsTheNextScroll()
    {
        using var clock = new MotionTestClockScope();
        var carousel = Create(CarouselVariant.MultiBrowse);
        var window = DialogTests.Show(carousel);
        try
        {
            var animation = carousel.AnimateScrollByAsync(240);
            for (var i = 0; i < 4; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(window); }
            var position = carousel.ScrollOffset;
            Assert.InRange(position, 1, 239);
            Assert.True(carousel.StopScrollAsync(cancellationToken: new CancellationToken(true)).IsCanceled);
            Assert.True(carousel.IsScrollInProgress);
            Assert.True(carousel.StopScrollAsync().IsCompletedSuccessfully);
            for (var i = 0; i < 20; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(window); }
            Assert.True(animation.IsCanceled);
            Assert.False(carousel.IsScrollInProgress);
            Assert.Equal(position, carousel.ScrollOffset);
            Assert.Equal(11, carousel.ScrollByAsync(11).Result);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void StopAtUserPriorityDrainsWheelInputBeforeAllowingTheNextProgrammaticScroll()
    {
        using var clock = new MotionTestClockScope();
        var carousel = Create(CarouselVariant.MultiBrowse);
        var window = DialogTests.Show(carousel);
        try
        {
            using (window.CaptureRenderedFrame()) { }
            var point = carousel.TranslatePoint(new Point(100, 50), window)!.Value;
            window.MouseWheel(point, new Vector(-5, 0)); Flush(window);
            Assert.True(carousel.IsScrollInProgress);
            Assert.True(carousel.StopScrollAsync().IsCanceled);
            window.MouseWheel(point, new Vector(-4, 0)); Flush(window);
            var offset = carousel.ScrollOffset;
            var stop = carousel.StopScrollAsync(MutatePriority.PreventUserInput);
            for (var i = 0; i < 12; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(window); }
            Assert.True(stop.IsCompletedSuccessfully);
            Assert.False(carousel.IsScrollInProgress);
            Assert.Equal(offset, carousel.ScrollOffset);
            Assert.Equal(16, carousel.ScrollByAsync(16).Result);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void RawDeltaAdvancesTheExistingAnimationPositionWithoutReplacingItsOwner()
    {
        using var clock = new MotionTestClockScope();
        var carousel = Create(CarouselVariant.Uncontained);
        var window = DialogTests.Show(carousel);
        try
        {
            var animation = carousel.AnimateScrollToItemAsync(3);
            for (var i = 0; i < 4; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(window); }
            var before = carousel.ScrollOffset;
            Assert.Equal(23, carousel.DispatchRawDelta(23));
            Assert.Equal(before + 23, carousel.ScrollOffset);
            Assert.True(carousel.IsScrollInProgress);
            for (var i = 0; i < 100; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(window); }
            Assert.True(animation.IsCompletedSuccessfully);
            Assert.False(carousel.IsScrollInProgress);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(CarouselVariant.MultiBrowse)]
    [InlineData(CarouselVariant.CenteredHero)]
    [InlineData(CarouselVariant.Uncontained)]
    public void ViewportResize_PreservesCurrentPageAndFraction(CarouselVariant variant)
    {
        var carousel = Create(variant); carousel.ItemWidth = 160;
        var window = DialogTests.Show(carousel);
        try
        {
            carousel.ScrollToItem(3); Flush(window);
            carousel.Width = 240; Flush(window);
            Assert.Equal(3, carousel.CurrentItem);
            Assert.Equal(0, carousel.CurrentItemOffsetFraction, 5);
            carousel.Width = 400; Flush(window);
            Assert.Equal(3, carousel.CurrentItem);
            Assert.Equal(0, carousel.CurrentItemOffsetFraction, 5);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void GrowingViewportDuringFocusUsesTheGridThatConsumedTheFrame()
    {
        using var clock = new MotionTestClockScope();
        var carousel = Create(CarouselVariant.MultiBrowse);
        carousel.Width = 240;
        carousel.ItemWidth = 160;
        var child = new Border { Focusable = true };
        ((CarouselItem)carousel.Items[1]!).Content = child;
        var window = DialogTests.Show(carousel, width: 480);
        try
        {
            window.SetRenderScaling(4);
            Flush(window);
            clock.SendFrame(TimeSpan.Zero);
            Assert.True(child.Focus());
            Flush(window);

            // Fixed Core carousel-resize.dynamic.multibrowse.ltr.grow, including
            // the old spring velocity and the new page size on the same frame.
            double[] offsets = [0, 23.75, 64.75, 102, 121.75, 141.5, 154, 161.5, 165.75, 168.5];
            for (var index = 0; index < offsets.Length; index++)
            {
                if (index == 4) carousel.Width = 400;
                // Publish before pumping layout, as in AvaloniaHost.Frame.
                MotionTestClockScope.CurrentFrameSource!.AdvanceBy(TimeSpan.FromMilliseconds(16));
                Flush(window);
                Assert.Equal(offsets[index], carousel.ScrollOffset);
            }
            for (var frame = 11; frame <= 40; frame++)
            {
                clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
                Flush(window);
                if (frame == 15) Assert.Equal(171.75, carousel.ScrollOffset);
            }
            Assert.True(child.IsFocused);
            Assert.False(carousel.IsScrollInProgress);
            Assert.Equal(172, carousel.ScrollOffset);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ShrinkingViewport_KeepsVisibleFocusInViewEvenWhenUserScrollingIsDisabled()
    {
        using var clock = new MotionTestClockScope();
        var carousel = Create(CarouselVariant.MultiBrowse); carousel.ItemWidth = 160;
        carousel.UserScrollEnabled = false;
        var child = new Border { Focusable = true };
        ((CarouselItem)carousel.Items[1]!).Content = child;
        var window = DialogTests.Show(carousel);
        try
        {
            child.Focus(); Flush(window); Advance(60);
            Assert.Equal(0, carousel.ScrollOffset);
            carousel.Width = 240; Flush(window);
            Assert.True(carousel.IsScrollInProgress);
            Advance(90);
            Assert.True(carousel.ScrollOffset > 0);
            Assert.True(child.IsFocused);
            Assert.False(carousel.IsScrollInProgress);
            carousel.Width = 400; Flush(window); Advance(90);
            Assert.False(carousel.IsScrollInProgress);
            Assert.Equal(0, clock.PendingFrameCount);
        }
        finally { window.Close(); }
        void Advance(int count) { for (var i = 0; i < count; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(window); } }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void FocusRelocation_ZeroDurationCompletesAndPreservesTwoWayBinding(bool rtl)
    {
        using var clock = new MotionTestClockScope();
        var carousel = Create(CarouselVariant.CenteredHero);
        carousel.Width = 320; carousel.ItemWidth = 160;
        carousel.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        var source = new HorizontalCarousel();
        carousel.Bind(HorizontalCarousel.ScrollOffsetProperty, new Avalonia.Data.Binding(nameof(HorizontalCarousel.ScrollOffset))
        { Source = source, Mode = Avalonia.Data.BindingMode.TwoWay });
        var child = new Border { Focusable = true };
        ((CarouselItem)carousel.Items[3]!).Content = child;
        var window = DialogTests.Show(carousel);
        try
        {
            window.MotionRoot.DurationScale = 0;
            carousel.ScrollToItem(3); Flush(window); child.Focus(); Flush(window);
            for (var i = 0; i < 3; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(window); }
            Assert.Equal(232, carousel.ScrollOffset);
            Assert.False(carousel.IsScrollInProgress);
            Assert.Equal(carousel.ScrollOffset, source.ScrollOffset);
            source.ScrollOffset = 100; Flush(window);
            Assert.Equal(100, carousel.ScrollOffset);
            Assert.Equal(0, clock.PendingFrameCount);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(CarouselVariant.CenteredHero, false, 4, 348)]
    [InlineData(CarouselVariant.CenteredHero, true, 4, 232)]
    [InlineData(CarouselVariant.MultiBrowse, false, 2, 504)]
    [InlineData(CarouselVariant.MultiBrowse, true, 2, 168)]
    [InlineData(CarouselVariant.Uncontained, false, 4, 704)]
    [InlineData(CarouselVariant.Uncontained, true, 4, 528)]
    public void FocusRelocation_UsesPhysicalPanelCoordinatesAndRetainsSettledPosition(CarouselVariant variant, bool rtl, int target, double expected)
    {
        using var clock = new MotionTestClockScope();
        var carousel = Create(variant);
        carousel.Width = 320; carousel.ItemWidth = 160;
        carousel.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        foreach (var item in carousel.Items.OfType<CarouselItem>()) item.Content = new Border { Focusable = true };
        var window = DialogTests.Show(carousel);
        try
        {
            window.SetRenderScaling(4); Flush(window);
            carousel.ScrollToItem(3); Flush(window);
            ((Control)((CarouselItem)carousel.Items[target]!).Content!).Focus(); Flush(window);
            for (var i = 0; i < 90; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(window); }
            Assert.Equal(expected, carousel.ScrollOffset);
            Assert.False(carousel.IsScrollInProgress);
            Assert.Equal(0, clock.PendingFrameCount);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void FocusRelocation_UsesPagerGridEvenWhenDisabledAndNavigationCancelsIt(bool rtl)
    {
        using var clock = new MotionTestClockScope();
        var carousel = Create(CarouselVariant.CenteredHero);
        carousel.Width = 320; carousel.ItemWidth = 160;
        carousel.UserScrollEnabled = false;
        carousel.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        foreach (var item in carousel.Items.OfType<CarouselItem>()) item.Content = new Border { Focusable = true };
        var window = DialogTests.Show(carousel);
        try
        {
            carousel.ScrollToItem(3); Flush(window);
            Assert.Equal(300, carousel.ScrollOffset);
            ((Control)((CarouselItem)carousel.Items[3]!).Content!).Focus(); Flush(window);
            Assert.True(carousel.IsScrollInProgress);
            Advance(90);
            Assert.Equal(232, carousel.ScrollOffset);
            Assert.False(carousel.IsScrollInProgress);
            carousel.ScrollToItem(3); Flush(window);
            ((Control)((CarouselItem)carousel.Items[4]!).Content!).Focus(); Flush(window);
            Advance(3); Assert.True(carousel.IsScrollInProgress);
            carousel.ScrollToItem(0); Advance(90);
            Assert.Equal(0, carousel.ScrollOffset); Assert.False(carousel.IsScrollInProgress);
            ((Control)((CarouselItem)carousel.Items[2]!).Content!).BringIntoView(); Flush(window);
            Advance(3); window.Content = null; Flush(window); Advance(90);
            Assert.False(carousel.IsScrollInProgress);
        }
        finally { window.Close(); }
        void Advance(int count) { for (var i = 0; i < count; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(window); } }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void PageKeys_ScrollViewportWithoutSnappingAndRespectChildHandling(bool rtl)
    {
        using var clock = new MotionTestClockScope();
        var carousel = Create(CarouselVariant.MultiBrowse);
        carousel.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        var button = new Button { Content = "Focusable content" };
        ((CarouselItem)carousel.Items[3]!).Content = button;
        var interactions = new List<MaterialInteractionEvent>();
        carousel.InteractionSource.Interaction += interactions.Add;
        var window = DialogTests.Show(carousel);
        try
        {
            carousel.ScrollToItem(3); Flush(window); button.Focus(); Flush(window);
            var initial = carousel.ScrollOffset;
            window.KeyPress(Key.PageDown, RawInputModifiers.None, PhysicalKey.PageDown, null); Flush(window);
            Assert.Equal(initial + (rtl ? -400 : 400), carousel.ScrollOffset);
            var afterDown = carousel.ScrollOffset;
            window.KeyRelease(Key.PageDown, RawInputModifiers.None, PhysicalKey.PageDown, null); Flush(window);
            Assert.Equal(afterDown, carousel.ScrollOffset);
            for (var i = 0; i < 90; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(window); }
            Assert.Equal(afterDown, carousel.ScrollOffset); // Page keys do not fling or snap.
            window.KeyPress(Key.PageUp, RawInputModifiers.None, PhysicalKey.PageUp, null); Flush(window);
            Assert.Equal(initial, carousel.ScrollOffset);
            window.KeyPress(Key.PageDown, RawInputModifiers.Control, PhysicalKey.PageDown, null); Flush(window);
            Assert.Equal(initial, carousel.ScrollOffset);
            carousel.UserScrollEnabled = false; window.KeyPress(Key.PageDown, RawInputModifiers.None, PhysicalKey.PageDown, null); Flush(window);
            Assert.Equal(initial, carousel.ScrollOffset);
            carousel.UserScrollEnabled = true;
            button.KeyDown += (_, e) => e.Handled = true;
            window.KeyPress(Key.PageDown, RawInputModifiers.None, PhysicalKey.PageDown, null); Flush(window);
            Assert.Equal(initial, carousel.ScrollOffset); Assert.Empty(interactions);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AutomationPagesAndPercentage_RespectBoundsAndUserScrolling(bool rtl)
    {
        using var clock = new MotionTestClockScope();
        var carousel = Create(CarouselVariant.MultiBrowse);
        carousel.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        var window = DialogTests.Show(carousel);
        try
        {
            var peer = ControlAutomationPeer.CreatePeerForElement(carousel)!;
            var scroll = Assert.IsAssignableFrom<IScrollProvider>(peer.GetProvider<IScrollProvider>());
            Assert.True(scroll.HorizontallyScrollable); Assert.False(scroll.VerticallyScrollable);
            Assert.Equal(0, scroll.HorizontalScrollPercent); Assert.InRange(scroll.HorizontalViewSize, 1, 99);
            scroll.Scroll(ScrollAmount.LargeIncrement, ScrollAmount.NoAmount); Advance();
            Assert.Equal(1, carousel.CurrentItem);
            scroll.Scroll(ScrollAmount.SmallDecrement, ScrollAmount.NoAmount); Advance();
            Assert.Equal(0, carousel.CurrentItem);
            scroll.Scroll(ScrollAmount.LargeDecrement, ScrollAmount.NoAmount); Advance();
            Assert.Equal(0, carousel.ScrollOffset);
            scroll.SetScrollPercent(100, ScrollPatternIdentifiers.NoScroll); Flush(window);
            Assert.Equal(carousel.MaximumScrollOffset, carousel.ScrollOffset); Assert.Equal(100, scroll.HorizontalScrollPercent);
            scroll.SetScrollPercent(50, ScrollPatternIdentifiers.NoScroll); Flush(window);
            Assert.Equal(carousel.MaximumScrollOffset / 2, carousel.ScrollOffset);
            Assert.Throws<ArgumentOutOfRangeException>(() => scroll.SetScrollPercent(double.NaN, -1));
            Assert.Throws<InvalidOperationException>(() => scroll.Scroll(ScrollAmount.NoAmount, ScrollAmount.LargeIncrement));
            carousel.UserScrollEnabled = false;
            Assert.Null(peer.GetProvider<IScrollProvider>()); Assert.False(scroll.HorizontallyScrollable);
            Assert.Throws<InvalidOperationException>(() => scroll.Scroll(ScrollAmount.SmallIncrement, ScrollAmount.NoAmount));
            carousel.ScrollToItem(0); Flush(window); Assert.Equal(0, carousel.CurrentItem);
            carousel.UserScrollEnabled = true; carousel.IsEnabled = false;
            Assert.Throws<ElementNotEnabledException>(() => scroll.SetScrollPercent(20, -1));
        }
        finally { window.Close(); }
        void Advance() { for (var i = 0; i < 90; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(window); } }
    }

    [AvaloniaFact]
    public void MouseLeavesContentClickable_AndNavigationPreservesTwoWayBinding()
    {
        using var clock = new MotionTestClockScope();
        var carousel = Create(CarouselVariant.MultiBrowse);
        var source = new HorizontalCarousel();
        carousel.Bind(HorizontalCarousel.ScrollOffsetProperty, new Avalonia.Data.Binding(nameof(HorizontalCarousel.ScrollOffset))
        { Source = source, Mode = Avalonia.Data.BindingMode.TwoWay });
        var button = new Button { Content = "Open", Width = 80, Height = 40 };
        ((CarouselItem)carousel.Items[0]!).Content = button;
        var clicks = 0; button.Click += (_, _) => clicks++;
        var window = DialogTests.Show(carousel);
        try
        {
            using (window.CaptureRenderedFrame()) { }
            var point = button.TranslatePoint(new Point(40, 20), window)!.Value;
            window.MouseDown(point, MouseButton.Left); window.MouseUp(point, MouseButton.Left);
            Assert.Equal(1, clicks);
            window.MouseDown(point, MouseButton.Left); window.MouseMove(point + new Vector(70, 0));
            window.MouseUp(point + new Vector(70, 0), MouseButton.Left);
            Assert.Equal(0, carousel.ScrollOffset); Assert.False(carousel.IsScrollInProgress);
            var animation = carousel.AnimateScrollToItemAsync(2);
            for (var i = 0; i < 90; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(window); }
            Assert.True(animation.IsCompletedSuccessfully);
            Assert.Equal(2, carousel.CurrentItem);
            Assert.Equal(carousel.ScrollOffset, source.ScrollOffset);
            source.ScrollOffset = 0; Flush(window);
            Assert.Equal(0, carousel.CurrentItem);
            carousel.ScrollToItem(3); Flush(window);
            Assert.Equal(carousel.ScrollOffset, source.ScrollOffset);
            source.ScrollOffset = 10; Flush(window);
            Assert.Equal(10, carousel.ScrollOffset);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TouchDrag_SlopReleaseDisableAndProgrammaticInterruptionPairInteractions(bool rtl)
    {
        using var clock = new MotionTestClockScope();
        var carousel = Create(CarouselVariant.MultiBrowse);
        carousel.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        var interactions = new List<MaterialInteractionEvent>();
        carousel.InteractionSource.Interaction += interactions.Add;
        var window = DialogTests.Show(carousel);
        using var touch = new HeadlessTouchInput(window);
        try
        {
            using (window.CaptureRenderedFrame()) { }
            carousel.ScrollToItem(2); Flush(window); var initial = carousel.ScrollOffset;
            Input(1000, RawPointerEventType.TouchBegin, 0);
            Input(1016, RawPointerEventType.TouchUpdate, 10);
            Assert.Equal(initial, carousel.ScrollOffset); Assert.Empty(interactions);
            Input(1024, RawPointerEventType.TouchUpdate, 18);
            Assert.Equal(initial, carousel.ScrollOffset);
            Assert.IsType<MaterialInteractionEvent.DragStart>(Assert.Single(interactions));
            Input(1032, RawPointerEventType.TouchUpdate, 70);
            Assert.Equal(initial + 52, carousel.ScrollOffset); Assert.True(carousel.IsScrollInProgress);
            Assert.True(carousel.StopScrollAsync().IsCanceled);
            Assert.True(carousel.ScrollByAsync(47).IsCanceled);
            Assert.True(carousel.AnimateScrollByAsync(-32).IsCanceled);
            Assert.Equal(initial + 52, carousel.ScrollOffset);
            Assert.Single(interactions);
            Input(1048, RawPointerEventType.TouchEnd, 70);
            Assert.Same(Assert.IsType<MaterialInteractionEvent.DragStart>(interactions[0]),
                Assert.IsType<MaterialInteractionEvent.DragStop>(interactions[1]).Start);
            Advance(100); Assert.False(carousel.IsScrollInProgress);
            Input(3000, RawPointerEventType.TouchBegin, 0);
            Input(3016, RawPointerEventType.TouchUpdate, 70);
            carousel.UserScrollEnabled = false; Flush(window);
            Assert.Same(interactions[2], Assert.IsType<MaterialInteractionEvent.DragCancel>(interactions[3]).Start);
            Advance(100); var disabled = carousel.ScrollOffset;
            Input(3032, RawPointerEventType.TouchEnd, 70);
            Input(5000, RawPointerEventType.TouchBegin, 0); Input(5016, RawPointerEventType.TouchUpdate, 70);
            Input(5032, RawPointerEventType.TouchEnd, 70);
            Assert.Equal(disabled, carousel.ScrollOffset); Assert.Equal(4, interactions.Count);
            carousel.UserScrollEnabled = true;
            Input(6000, RawPointerEventType.TouchBegin, 0); Input(6016, RawPointerEventType.TouchUpdate, 70);
            carousel.ScrollToItem(1); Flush(window);
            Assert.Same(interactions[4], Assert.IsType<MaterialInteractionEvent.DragCancel>(interactions[5]).Start);
            Input(6032, RawPointerEventType.TouchUpdate, 120); Input(6048, RawPointerEventType.TouchEnd, 120);
            Assert.Equal(1, carousel.CurrentItem); Assert.False(carousel.IsScrollInProgress);
            Input(7000, RawPointerEventType.TouchBegin, 0); Input(7016, RawPointerEventType.TouchUpdate, 70);
            carousel.UserScrollEnabled = false;
            // A pending configuration-commit rebound must not revive after a newer navigation.
            carousel.ScrollToItem(4); Advance(100);
            Assert.Equal(4, carousel.CurrentItem); Assert.False(carousel.IsScrollInProgress);
            Assert.Same(interactions[6], Assert.IsType<MaterialInteractionEvent.DragCancel>(interactions[7]).Start);

            Input(7032, RawPointerEventType.TouchEnd, 70);
            carousel.UserScrollEnabled = true;
            var anchor = carousel.ScrollOffset;
            Input(8000, RawPointerEventType.TouchBegin, 0); Input(8016, RawPointerEventType.TouchUpdate, 70);
            Assert.True(carousel.ScrollOffset > anchor);
            Assert.True(carousel.StopScrollAsync(MutatePriority.UserInput).IsCompletedSuccessfully);
            Assert.Same(interactions[8], Assert.IsType<MaterialInteractionEvent.DragCancel>(interactions[9]).Start);
            Input(8032, RawPointerEventType.TouchUpdate, 120); Input(8048, RawPointerEventType.TouchEnd, 120);
            Advance(100);
            Assert.False(carousel.IsScrollInProgress);
            Assert.Equal(anchor, carousel.ScrollOffset);
        }
        finally { window.Close(); }
        void Input(ulong time, RawPointerEventType type, double distance)
        {
            var left = Math.Min(carousel.TranslatePoint(default, window)!.Value.X,
                carousel.TranslatePoint(new Point(carousel.Bounds.Width, 0), window)!.Value.X);
            var point = new Point(left + 200 + (rtl ? distance : -distance), carousel.TranslatePoint(new Point(0, 60), window)!.Value.Y);
            touch.Send(time, type, point);
            Flush(window);
        }
        void Advance(int count) { for (var i = 0; i < count; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(window); } }
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void TouchVelocity_IncludesMovesBeforeSlopAndExcludesWindowMovement(bool rtl, bool moveWindow)
    {
        using var clock = new MotionTestClockScope();
        using var touch = new TouchDevice();
        var carousel = Create(CarouselVariant.MultiBrowse);
        carousel.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        var window = DialogTests.Show(carousel);
        try
        {
            using (window.CaptureRenderedFrame()) { }
            carousel.ScrollToItem(2); Flush(window);
            var anchor = carousel.ScrollOffset;
            var start = window.Position;
            void Input(ulong time, RawPointerEventType type, int distance)
            {
                if (moveWindow) window.Position = new PixelPoint(start.X + (rtl ? -distance : distance), start.Y);
                SendTouch(window, carousel, touch, time, type, distance);
            }

            // With only DOWN and the 20 DIP move the velocity exceeds 400 DIP/s.
            // An earlier 17 DIP sample slows the release. In the moving-window case
            // the finger stays stationary on screen despite the two local moves.
            Input(1000, RawPointerEventType.TouchBegin, 0);
            Input(1016, RawPointerEventType.TouchUpdate, moveWindow ? 8 : 17);
            Assert.Equal(anchor, carousel.ScrollOffset);
            Input(1032, RawPointerEventType.TouchUpdate, 20);
            Assert.Equal(anchor + 2, carousel.ScrollOffset);
            Input(1048, RawPointerEventType.TouchEnd, 20);
            for (var i = 0; i < 100; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(window); }
            Assert.Equal(anchor, carousel.ScrollOffset);
        }
        finally { window.Close(); }
    }

    private static void SendTouch(MotionTestWindow window, HorizontalCarousel carousel, TouchDevice touch,
        ulong time, RawPointerEventType type, double distance)
    {
        var rtl = carousel.FlowDirection == FlowDirection.RightToLeft;
        var left = Math.Min(carousel.TranslatePoint(default, window)!.Value.X,
            carousel.TranslatePoint(new Point(carousel.Bounds.Width, 0), window)!.Value.X);
        var point = new Point(left + 200 + (rtl ? distance : -distance), carousel.TranslatePoint(new Point(0, 60), window)!.Value.Y);
        var root = (IInputRoot)window.PlatformImpl!.GetType().GetProperty("InputRoot")!.GetValue(window.PlatformImpl)!;
        window.PlatformImpl.Input!(new RawTouchEventArgs(touch, time, root, type, point, RawInputModifiers.None, 1));
        Flush(window);
    }

    [Fact]
    public void ScrollConsumption_RetainsFractionAndReportsOnlyUnconsumedBoundaryDelta()
    {
        var position = new CarouselScrollPosition();
        position.Rebase(0, 4);
        Assert.Equal(.2f, position.Consume(.2f, 100));
        Assert.Equal(0, position.Position);
        position.Consume(.2f, 100); position.Consume(.2f, 100);
        Assert.Equal(1, position.Position);
        Assert.Equal(.25, position.Value);
        Assert.True(position.LastScrolledForward);
        position.Consume(-.1f, 100);
        Assert.True(position.LastScrolledForward); // No integer movement: retain direction.
        Assert.Equal(-1, position.Consume(-20, 100));
        Assert.Equal(0, position.Position);
        position.Rebase(24, 4);
        Assert.Equal(4, position.Consume(20, 100));
        Assert.Equal(25, position.Value);
    }

    [AvaloniaTheory]
    [InlineData(CarouselFlingMode.SingleAdvance)]
    [InlineData(CarouselFlingMode.MultiBrowse)]
    [InlineData(CarouselFlingMode.NoSnap)]
    public void Fling_ConsumesVelocityAndCanBeInterrupted(CarouselFlingMode mode)
    {
        using var clock = new MotionTestClockScope();
        var carousel = Create(CarouselVariant.MultiBrowse); carousel.FlingMode = mode;
        var window = DialogTests.Show(carousel);
        try
        {
            carousel.ScrollToItem(2); Flush(window);
            carousel.ScrollOffset += 45; Flush(window);
            var initial = carousel.ScrollOffset;
            var task = carousel.FlingAsync(1400);
            Advance(150);
            Assert.True(task.IsCompletedSuccessfully); Assert.False(carousel.IsScrollInProgress);
            Assert.True(carousel.ScrollOffset > initial);
            if (mode != CarouselFlingMode.NoSnap) Assert.Equal(0, carousel.CurrentItemOffsetFraction, 2);
            using var cancellation = new CancellationTokenSource();
            carousel.ScrollToItem(3); Flush(window);
            carousel.ScrollOffset -= 45; Flush(window);
            carousel.SnapAnimationSpec = new TweenSpec<float>(TimeSpan.FromMilliseconds(500));
            var back = carousel.FlingAsync(-200, cancellation.Token);
            Advance(3); Assert.True(carousel.IsScrollInProgress); var progressed = carousel.ScrollOffset;
            cancellation.Cancel(); Flush(window);
            Assert.True(back.IsCompletedSuccessfully); Assert.False(carousel.IsScrollInProgress);
            Assert.Equal(progressed, carousel.ScrollOffset);
        }
        finally { window.Close(); }
        void Advance(int count) { for (var i = 0; i < count; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(window); } }
    }

    [Fact]
    public void Keylines_WithoutFocalItemsOrWithInvalidPivotAreEmpty()
    {
        Assert.Empty(CarouselKeylineList.Create(100, 0, []));
        Assert.Empty(CarouselKeylineList.Create(100, 0, [(10, true), (10, true)]));
        Assert.Empty(CarouselKeylineList.Create(100, 0, [(0, false), (-10, false)]));
        Assert.Empty(CarouselKeylineList.Create(100, 0, [(100, false)], pivotIndex: 10, pivotOffset: 50));
        Assert.Empty(CarouselKeylineList.Create(100, 0, [(100, false)], pivotIndex: -1));
    }

    [Theory]
    [InlineData(CarouselVariant.MultiBrowse)]
    [InlineData(CarouselVariant.Uncontained)]
    [InlineData(CarouselVariant.CenteredHero)]
    public void Keylines_NegativeCarouselSizeReturnsEmptyList(CarouselVariant variant)
    {
        Assert.Empty(CarouselKeylines.Create(variant, -10, 100, 0, 5, 40, 56, 10));
    }

    [Theory]
    [InlineData(CarouselVariant.MultiBrowse)]
    [InlineData(CarouselVariant.Uncontained)]
    [InlineData(CarouselVariant.CenteredHero)]
    public void Strategy_ShiftsBothEdgesAndRetainsAllKeylines(CarouselVariant variant)
    {
        var keylines = CarouselKeylines.Create(variant, 400, 180, 8, 10, 40, 56, 10);
        var strategy = new CarouselStrategy(keylines, 400, 8, 0, 0);
        Assert.True(strategy.IsValid);
        Assert.True(strategy.StartSteps[^1].IsFirstFocalAtStart);
        Assert.True(strategy.EndSteps[^1].IsLastFocalAtEnd(400));
        foreach (var offset in new[] { 0f, 10, 100, 400, strategy.MaxScrollOffset(10) })
        {
            var step = strategy.GetKeylines(offset, strategy.MaxScrollOffset(10));
            Assert.Equal(keylines.Count, step.Count);
            Assert.All(step, k => Assert.True(float.IsFinite(k.Size) && k.Size > 0));
        }
        Assert.Equal(0, strategy.SnapPosition(0, 10));
        Assert.True(strategy.SnapPosition(9, 10) > 0);
    }

    [AvaloniaTheory]
    [InlineData(CarouselVariant.MultiBrowse, false)]
    [InlineData(CarouselVariant.MultiBrowse, true)]
    [InlineData(CarouselVariant.Uncontained, false)]
    [InlineData(CarouselVariant.Uncontained, true)]
    [InlineData(CarouselVariant.CenteredHero, false)]
    [InlineData(CarouselVariant.CenteredHero, true)]
    public void Container_UsesFullSizeContentAndMasksAtFocalPositions(CarouselVariant variant, bool rtl)
    {
        var carousel = Create(variant); carousel.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        var window = DialogTests.Show(carousel);
        try
        {
            var items = carousel.Items.Cast<CarouselItem>().ToArray();
            Assert.InRange(carousel.GetRealizedContainers().Count(), 1, 7);
            Assert.True(carousel.MaximumScrollOffset > 0);
            var width = items[0].Bounds.Width;
            carousel.ScrollToItem(3); Flush(window);
            Assert.Equal(3, carousel.CurrentItem);
            Assert.Equal(0, carousel.CurrentItemOffsetFraction, 5);
            Assert.All(carousel.GetRealizedContainers(), item => Assert.Equal(width, item.Bounds.Width));
            Assert.True(items[3].DrawInfo.Size > items[4].DrawInfo.MinSize);
            carousel.ScrollToItem(100); Flush(window);
            Assert.Equal(7, carousel.CurrentItem);
            var origin = items[7].TranslatePoint(items[7].DrawInfo.MaskRect.Position, carousel)!.Value;
            Assert.InRange(origin.X, -0.01, carousel.Bounds.Width);
            Assert.InRange(origin.X + items[7].DrawInfo.Size, 0, carousel.Bounds.Width + .01);
            Assert.NotNull(items[7].GetVisualDescendants().OfType<CarouselMask>().Single(m => m.Name == "PART_Mask").Clip);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ItemsSource_EmptyAndReplacementRefreshExtentAndContent()
    {
        var carousel = Create(CarouselVariant.CenteredHero);
        carousel.Items.Clear();
        var window = DialogTests.Show(carousel);
        try
        {
            Assert.Equal(0, carousel.MaximumScrollOffset);
            carousel.ItemsSource = Enumerable.Range(0, 6).ToArray();
            carousel.ItemTemplate = new FuncDataTemplate<int>((i, _) => new Border { Background = Brushes.Coral, Tag = i });
            Flush(window); carousel.ScrollToItem(5); Flush(window);
            Assert.Equal(5, carousel.CurrentItem);
            carousel.ItemsSource = new[] { 42 }; Flush(window);
            Assert.Equal(0, carousel.MaximumScrollOffset);
            Assert.Equal(0, carousel.CurrentItem);
            Assert.Equal(42, carousel.GetVisualDescendants().OfType<Border>().Single(b => b.Tag is int).Tag);
            carousel.ItemsSource = Array.Empty<int>(); Flush(window);
            Assert.Equal(0, carousel.CurrentItem);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ProgrammaticAnimation_SnapCancellationDetachAndRemount(bool rebuild)
    {
        using var clock = new MotionTestClockScope();
        var carousel = Create(CarouselVariant.MultiBrowse);
        var window = DialogTests.Show(carousel);
        try
        {
            var task = carousel.AnimateScrollToItemAsync(1, new TweenSpec<float>(TimeSpan.FromMilliseconds(160)));
            Advance(5); Assert.True(carousel.IsScrollInProgress); Assert.True(carousel.ScrollOffset > 0);
            carousel.ScrollToItem(3); Flush(window);
            Assert.True(task.IsCompletedSuccessfully); Assert.False(carousel.IsScrollInProgress); Assert.Equal(3, carousel.CurrentItem);
            var next = carousel.AnimateScrollToItemAsync(4);
            Advance(3);
            if (rebuild) await AnimationScope.Get(carousel).Diagnostics.EndAsync();
            Advance(87);
            Assert.True(next.IsCompletedSuccessfully); Assert.Equal(4, carousel.CurrentItem);
            var detached = carousel.AnimateScrollToItemAsync(2); Advance(3);
            window.Content = null; Flush(window);
            Assert.True(detached.IsCompletedSuccessfully); Assert.False(carousel.IsScrollInProgress);
            window.Content = carousel; Flush(window); carousel.ScrollToItem(0); Flush(window);
            Assert.Equal(0, carousel.CurrentItem);
        }
        finally { window.Close(); }
        void Advance(int count) { for (var i = 0; i < count; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); Flush(window); } }
    }

    [AvaloniaTheory]
    [InlineData(CarouselVariant.Uncontained)]
    [InlineData(CarouselVariant.MultiBrowse)]
    [InlineData(CarouselVariant.CenteredHero)]
    public async Task AwaitableJumpSurvivesFirstMountAndReadsTheCurrentCollection(CarouselVariant variant)
    {
        var carousel = Create(variant);
        using var cancelled = new CancellationTokenSource();
        var abandoned = carousel.ScrollToItemAsync(2, cancelled.Token);
        var jump = carousel.ScrollToItemAsync(3);
        Assert.False(jump.IsCompleted);
        Assert.False(carousel.IsScrollInProgress);
        cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => abandoned);
        carousel.Items.RemoveAt(7);
        var window = DialogTests.Show(carousel);
        try
        {
            await jump.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(3, carousel.CurrentItem);
            Assert.False(carousel.IsScrollInProgress);
            var offset = carousel.ScrollOffset;
            carousel.ScrollToItem(3);
            Flush(window);
            Assert.Equal(offset, carousel.ScrollOffset);
            window.Content = null;
            var reattached = carousel.ScrollToItemAsync(1);
            Assert.False(reattached.IsCompleted);
            window.Content = carousel;
            Flush(window);
            await reattached.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(1, carousel.CurrentItem);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task EmptyFirstLayoutCompletesDistanceAndJumpWhileAnEmptyAnimationIsAlreadyDone()
    {
        var carousel = Create(CarouselVariant.Uncontained);
        carousel.Items.Clear();
        var distance = carousel.ScrollByAsync(28);
        var jump = carousel.ScrollToItemAsync(9);
        Assert.False(distance.IsCompleted);
        Assert.False(jump.IsCompleted);
        Assert.True(carousel.AnimateScrollToItemAsync(9).IsCompletedSuccessfully);
        var window = DialogTests.Show(carousel);
        try
        {
            await Task.WhenAll(jump, distance).WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(0, distance.Result);
            Assert.Equal(0, carousel.CurrentItem);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task DistanceRequestedBeforePlacementUsesTheFirstMeasuredRange()
    {
        var carousel = Create(CarouselVariant.Uncontained);
        var distance = carousel.ScrollByAsync(48);
        Assert.False(distance.IsCompleted);
        var window = DialogTests.Show(carousel);
        try
        {
            Assert.Equal(48, await distance.WaitAsync(TimeSpan.FromSeconds(5)));
            Assert.Equal(48, carousel.ScrollOffset);
        }
        finally { window.Close(); }
    }

    private static HorizontalCarousel Create(CarouselVariant variant)
    {
        var carousel = new HorizontalCarousel { Width = 400, Height = 120, Variant = variant, ItemWidth = 180, ItemSpacing = 8 };
        for (var i = 0; i < 8; i++) carousel.Items.Add(new CarouselItem { Background = Brushes.CornflowerBlue, CornerRadius = new(16) });
        return carousel;
    }
    private static void Flush(Window window) { Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); Dispatcher.UIThread.RunJobs(); }
}
