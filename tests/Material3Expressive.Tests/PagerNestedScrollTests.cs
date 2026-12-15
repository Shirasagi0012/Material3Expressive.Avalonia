using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using ComposeAnimation;
using Material3Expressive.Foundation.Input;
using Avalonia.Threading;
using Material3Expressive.Components;
using Material3Expressive.Styles;
using Xunit;
using Material3Expressive.TestSupport;

namespace Material3Expressive.Tests;

public class PagerNestedScrollTests
{
    [AvaloniaTheory]
    [InlineData(8)]
    [InlineData(29)]
    public void PhysicalParentNeverRecapturesASameAxisPager(double firstMove)
    {
        using var clock = new MotionTestClockScope();
        var state = new ScrollFieldState(60, 20);
        var field = new ScrollField { State = state, Height = 200, Width = 120 };
        var viewer = Viewer(field);
        var window = Show(viewer);
        try
        {
            using var touch = new HeadlessTouchInput(window);
            clock.SendFrame(TimeSpan.Zero);
            var path = new List<string>();
            void Record(object? sender, PointerEventArgs e) =>
                path.Add($"{e.Timestamp} {e.Source?.GetType().Name} captured={e.Pointer.Captured?.GetType().Name} " +
                         $"handled={e.Handled} scrolled={viewer.Offset.Y} child={state.OffsetFraction}");
            window.AddHandler(InputElement.PointerPressedEvent, Record, RoutingStrategies.Bubble, true);
            window.AddHandler(InputElement.PointerMovedEvent, Record, RoutingStrategies.Bubble, true);
            var startPage = state.CurrentPage;
            Send(window, touch, RawPointerEventType.TouchBegin, 100, 140);
            Send(window, touch, RawPointerEventType.TouchUpdate, 116, 140 - firstMove);
            Send(window, touch, RawPointerEventType.TouchUpdate, 132, 94);
            Send(window, touch, RawPointerEventType.TouchUpdate, 148, 90);
            // Only the child's 18 DIP slop is deducted. Neither the full 50
            // nor any of the remaining 32 DIP should reach the outer viewer.
            Assert.True(state.IsScrollInProgress, string.Join(Environment.NewLine, path));
            Assert.Equal(32, Math.Round((state.CurrentPage - startPage + state.OffsetFraction) * state.PageSize));
            Assert.Equal(0, viewer.Offset.Y);
            Send(window, touch, RawPointerEventType.TouchEnd, 260, 90);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void VerticalViewportKeepsOrthogonalTouchOverAHorizontalPager()
    {
        using var clock = new MotionTestClockScope();
        var carousel = new HorizontalCarousel { Height = 120, ItemWidth = 80, Variant = CarouselVariant.Uncontained };
        for (var i = 0; i < 8; i++) carousel.Items.Add(new CarouselItem());
        var viewer = Viewer(carousel);
        var window = Show(viewer);
        try
        {
            using var touch = new HeadlessTouchInput(window);
            clock.SendFrame(TimeSpan.Zero);
            Send(window, touch, RawPointerEventType.TouchBegin, 100, 100);
            Send(window, touch, RawPointerEventType.TouchUpdate, 116, 65);
            Send(window, touch, RawPointerEventType.TouchUpdate, 132, 30);
            Assert.True(viewer.Offset.Y > 0);
            Assert.Equal(0, carousel.ScrollOffset);
            Send(window, touch, RawPointerEventType.TouchEnd, 260, 30);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void PanOffersTheUnconsumedRemainderToTheOuterViewportInTheSameEvent()
    {
        using var clock = new MotionTestClockScope();
        var state = ScrollFieldState.Restore(7, new(ScrollFieldState.PageCount - 1, -.25f));
        var field = new ScrollField { State = state, Height = 200, Width = 120 };
        var viewer = Viewer(field);
        var window = Show(viewer);
        try
        {
            clock.SendFrame(TimeSpan.Zero);
            var available = Math.Round(state.PageSize * .25);
            Assert.True(MaterialScrollInput.RaisePan(field, 1, PanPhase.Update, new(new(0, 60), 10)));
            Render(window);
            Assert.Equal(0, state.OffsetFraction);
            Assert.Equal(60 - available, viewer.Offset.Y);
            Assert.True(MaterialScrollInput.RaisePan(field, 1, PanPhase.End, new(default, 140)));
            Render(window);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task PhysicalParentFlingSurvivesScopeRebuildAndStopsOnNewInput()
    {
        using var clock = new MotionTestClockScope();
        var source = new Border { Height = 90 };
        var viewer = Viewer(source);
        var window = Show(viewer);
        try
        {
            var release = MaterialScrollInput.DispatchFlingAsync(source, Orientation.Vertical, -1000,
                (_, _) => Task.FromResult(0f));
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            var before = viewer.Offset.Y;
            Assert.True(before > 0);
            await AnimationScope.Get(viewer).Diagnostics.EndAsync();
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.True(viewer.Offset.Y > before);
            Assert.False(release.IsCompleted);
            MaterialScrollInput.DispatchScroll(source, Orientation.Vertical, 4, _ => 0);
            var interrupted = viewer.Offset;
            clock.AdvanceBy(TimeSpan.FromMilliseconds(160));
            Assert.True(release.IsCompleted);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => release);
            Assert.Equal(interrupted, viewer.Offset);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task AncestorsConsumeOutsideInAndObserveTheBodyInsideOut()
    {
        var calls = new List<string>();
        var source = new Border();
        var inner = new Border { Child = source };
        var outer = new Border { Child = inner };
        MaterialScrollInput.SetNestedScrollConnection(outer, new Trace("outer", 3, 2, calls));
        MaterialScrollInput.SetNestedScrollConnection(inner, new Trace("inner", 5, 4, calls));

        Assert.Equal(24, MaterialScrollInput.DispatchScroll(source, Orientation.Vertical, 30, amount =>
        {
            Assert.Equal(22, amount);
            return 10;
        }));
        Assert.Equal(["outer pre 30", "inner pre 27", "inner post 10 12", "outer post 14 8"], calls);
        calls.Clear();
        Assert.Equal(24, await MaterialScrollInput.DispatchFlingAsync(source, Orientation.Vertical, 30,
            (amount, _) => Task.FromResult(amount - 12)));
        Assert.Equal(["outer pre 30", "inner pre 27", "inner post 10 12", "outer post 14 8"], calls);
        calls.Clear();
        MaterialScrollInput.SetNestedScrollEnabled(outer, false);
        Assert.Equal(12, MaterialScrollInput.DispatchScroll(source, Orientation.Vertical, 30, _ => 12));
        Assert.Empty(calls);
    }

    [AvaloniaFact]
    public void PartiallyScrolledPagerReturnsToSnapBeforeMovingDescendantAndStopsInnerInertia()
    {
        using var clock = new MotionTestClockScope();
        var state = new ScrollFieldState(60, 20);
        var field = new ScrollField { State = state, Height = 200, Width = 120 };
        var window = Show(field);
        try
        {
            clock.SendFrame(TimeSpan.Zero);
            var child = field.GetVisualDescendants().OfType<ScrollFieldNumber>().Single(n => n.IsSelected);
            Assert.Equal(-20, MaterialScrollInput.DispatchScroll(child, Orientation.Vertical, -20, _ => 0));
            Assert.Equal(20, Math.Round(state.OffsetFraction * state.PageSize));
            Assert.Equal(24, MaterialScrollInput.DispatchScroll(child, Orientation.Vertical, 24, remaining =>
            {
                Assert.Equal(4, remaining);
                return remaining;
            }));
            Assert.Equal(0, state.OffsetFraction);
            Assert.Throws<OperationCanceledException>(() =>
                MaterialScrollInput.DispatchScroll(child, Orientation.Vertical, -20, _ => 0, isUserInput: false));
            MaterialScrollInput.DispatchScroll(child, Orientation.Vertical, -12, _ => 0);
            var released = MaterialScrollInput.DispatchFlingAsync(child, Orientation.Vertical, -2500,
                (_, _) => Task.FromResult(0f));
            for (var i = 0; i < 70; i++) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.True(released.IsCompletedSuccessfully);
            Assert.Equal(-2500, released.GetAwaiter().GetResult());
            Assert.Equal(20, state.SelectedOption);
            Assert.Equal(0, state.OffsetFraction);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void NestedCarouselReceivesRawHorizontalMovementInPhysicalDirection(bool rtl)
    {
        using var clock = new MotionTestClockScope();
        var carousel = new HorizontalCarousel
        {
            Height = 120, ItemWidth = 80, Variant = CarouselVariant.Uncontained,
            FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight
        };
        for (var i = 0; i < 8; i++) carousel.Items.Add(new CarouselItem { Content = new Border() });
        var window = Show(carousel);
        try
        {
            var child = carousel.GetVisualDescendants().OfType<CarouselItem>().First();
            var delta = rtl ? 24 : -24;
            Assert.Equal(delta, MaterialScrollInput.DispatchScroll(child, Orientation.Horizontal, delta, _ => 0));
            Assert.Equal(24, carousel.ScrollOffset);
            Assert.Equal(0, MaterialScrollInput.DispatchScroll(child, Orientation.Vertical, 18, _ => 0));
            carousel.UserScrollEnabled = false;
            Assert.Equal(0, MaterialScrollInput.DispatchScroll(child, Orientation.Horizontal, delta, _ => 0));
            Assert.Equal(24, carousel.ScrollOffset);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void SearchConsumesBeforeTheFieldAndTheSiblingToolbarOnlySeesTheBodyAtDensityTwo()
    {
        using var clock = new MotionTestClockScope();
        var state = new ScrollFieldState(60, 20);
        var field = new ScrollField { State = state, Height = 200, Width = 120 };
        var search = new SearchBarScrollState(-64, 0, 0);
        var scope = new AppBarScrollScope { Child = field, SearchScrollBehavior = new(search) };
        var behavior = FloatingToolbarDefaults.ExitAlwaysScrollBehavior(FloatingToolbarExitDirection.Bottom);
        var toolbar = new HorizontalFloatingToolbar
        {
            Content = new Border { Width = 48, Height = 48 }, ScrollBehavior = behavior
        };
        var host = new Grid { Children = { scope, toolbar } };
        MaterialScrollInput.SetNestedScrollConnection(host, behavior);
        var window = Show(host);
        try
        {
            window.SetRenderScaling(2);
            Render(window);
            clock.SendFrame(TimeSpan.Zero);
            Assert.True(MaterialScrollInput.RaisePan(field, 1, PanPhase.Update, new(new(0, 30), 10)));
            Render(window);
            Assert.Equal(-30, search.ScrollOffset);
            Assert.Equal(0, state.OffsetFraction);
            Assert.Equal(0, behavior.State.ContentOffset);
            Assert.True(MaterialScrollInput.RaisePan(field, 1, PanPhase.Update, new(new(0, 44), 26)));
            Render(window);
            // SearchBar.kt consumes the whole crossing event as long as the clamped
            // offset changed. Only the next move reaches the field.
            Assert.Equal(-64, search.ScrollOffset);
            Assert.Equal(0, state.OffsetFraction);
            Assert.Equal(0, behavior.State.ContentOffset);
            Assert.True(MaterialScrollInput.RaisePan(field, 1, PanPhase.Update, new(new(0, 10), 42)));
            Render(window);
            Assert.Equal(20, Math.Round(state.PageSize * state.OffsetFraction));
            Assert.Equal(-10, behavior.State.ContentOffset);
            Assert.Equal(-10, behavior.State.Offset);
            // Isolate the toolbar for the field's reverse snap.
            scope.SearchScrollBehavior!.CanScroll = false;
            Assert.True(MaterialScrollInput.RaisePan(field, 1, PanPhase.End, new(default, 150)));
            for (var i = 0; i < 110; i++) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.Equal(0, state.OffsetFraction);
            Assert.Equal(0, behavior.State.Offset);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void SheetConsumesVerticalPanBeforeTheFieldUntilGesturesOrAutomaticHandlingAreDisabled()
    {
        using var clock = new MotionTestClockScope();
        var state = new ScrollFieldState(60, 20);
        var field = new ScrollField { State = state, Height = 180, Width = 120 };
        var sheet = new BottomSheet
        {
            State = new SheetState(SheetValue.PartiallyExpanded),
            Content = new StackPanel { Height = 210, Children = { field } }
        };
        var window = Show(sheet);
        try
        {
            window.SetRenderScaling(2);
            Render(window);
            clock.SendFrame(TimeSpan.Zero);
            var offset = sheet.State.CurrentOffset;
            Assert.True(MaterialScrollInput.RaisePan(field, 1, PanPhase.Update, new(new(0, 12), 10)));
            Render(window);
            Assert.Equal(offset - 12, sheet.State.CurrentOffset);
            Assert.Equal(0, state.OffsetFraction);
            sheet.GesturesEnabled = false;
            MaterialScrollInput.RaisePan(field, 1, PanPhase.Update, new(new(0, 6), 26));
            Render(window);
            Assert.Equal(12, Math.Round(state.OffsetFraction * state.PageSize));
            sheet.AutoConnectScroll = false;
            sheet.GesturesEnabled = true;
            MaterialScrollInput.RaisePan(field, 1, PanPhase.Update, new(new(0, 6), 42));
            Render(window);
            Assert.Equal(offset - 12, sheet.State.CurrentOffset);
            Assert.Equal(24, Math.Round(state.OffsetFraction * state.PageSize));
            MaterialScrollInput.RaisePan(field, 1, PanPhase.End, new(default, 150));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void PullHostReceivesOnlyTheExcessPastTheFirstPageAndRefreshesOnceOnRelease()
    {
        using var clock = new MotionTestClockScope();
        var state = ScrollFieldState.Restore(7, new(0, .25f));
        var field = new ScrollField { State = state, Height = 200, Width = 120 };
        var host = new PullToRefreshHost { Content = field, RefreshThreshold = 60 };
        var count = 0;
        host.RefreshRequested += (_, _) => count++;
        var window = Show(host);
        try
        {
            window.SetRenderScaling(2);
            Render(window);
            clock.SendFrame(TimeSpan.Zero);
            var initial = Math.Round(state.PageSize * .25);
            Assert.True(initial > 0);
            Assert.True(MaterialScrollInput.RaisePan(field, 1, PanPhase.Update, new(new(0, -200), 10)));
            Render(window);
            Assert.Equal(0, state.OffsetFraction);
            Assert.Equal(400 - initial, host.ScrollBehavior.DistancePulled);
            Assert.True(host.ActualState.DistanceFraction > 1);
            Assert.Equal(0, count);
            Assert.True(MaterialScrollInput.RaisePan(field, 1, PanPhase.End, new(default, 150)));
            for (var i = 0; i < 110; i++) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.Equal(1, count);
            Assert.Equal(0, host.ActualState.DistanceFraction);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void CalendarAtLastMonthHandsSamePanRemainderToItsAncestor(bool vertical, bool rtl)
    {
        using var clock = new MotionTestClockScope();
        var first = new DateOnly(2024, 1, 1);
        var last = first.AddMonths(1);
        Control Month(DateOnly _) => new Border { Height = 120 };
        Control calendar = vertical
            ? new DateRangeMonthList(first, last, first, Month, _ => { })
            : new DateMonthStrip(first, last, first, Month, _ => { }, () => new());
        calendar.Width = calendar.Height = 120;
        calendar.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        var host = new Border { Child = calendar };
        var calls = new List<string>();
        MaterialScrollInput.SetNestedScrollConnection(host, new Trace("host", 0, 0, calls));
        var window = Show(host);
        try
        {
            clock.SendFrame(TimeSpan.Zero);
            var sign = rtl ? 1 : -1;
            Vector delta = vertical ? new(0, 164) : new(-sign * 164, 0);
            Assert.True(MaterialScrollInput.RaisePan(calendar, 6, PanPhase.Update, new(delta, 10)));
            Render(window);
            Assert.Equal(last, vertical ? ((DateRangeMonthList)calendar).FirstVisibleMonth
                : ((DateMonthStrip)calendar).FirstVisibleMonth);
            Assert.Equal([$"host pre {sign * 164}", $"host post {sign * 120} {sign * 44}"], calls);
            Assert.True(MaterialScrollInput.RaisePan(calendar, 6, PanPhase.End, new(default, 140)));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void YearPickerRoutesOnlyTheRemainderPastItsFirstRow(bool nested)
    {
        using var clock = new MotionTestClockScope();
        var first = new DateOnly(2024, 2, 1);
        var picker = new Material3Expressive.Components.DatePicker
        {
            MinYear = 2024, MaxYear = 2069, DisplayedMonth = first,
            Culture = System.Globalization.CultureInfo.GetCultureInfo("en-US")
        };
        var host = new Border { Child = picker };
        var calls = new List<string>();
        MaterialScrollInput.SetNestedScrollConnection(host, new Trace("host", 5, 20, calls));
        if (!nested) MaterialScrollInput.SetNestedScrollEnabled(host, false);
        var window = DialogTests.Show(host, 560);
        try
        {
            var toggle = picker.GetVisualDescendants().OfType<Button>().Single(
                button => AutomationProperties.GetName(button) == "Activate to change the year");
            Assert.IsAssignableFrom<IInvokeProvider>(ControlAutomationPeer.CreatePeerForElement(toggle)).Invoke();
            for (var i = 0; i < 40; i++) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Render(window);
            var years = Assert.Single(picker.GetVisualDescendants().OfType<DatePickerLazyColumn>());
            Assert.Equal(32, years.Consume(32));
            Render(window);
            Assert.Equal(32, years.FirstVisibleOffset);
            Assert.Empty(calls);

            var cell = years.GetVisualDescendants().OfType<Button>().Single(button => Equals(button.Tag, 2027));
            Assert.True(MaterialScrollInput.RaisePan(cell, 7, PanPhase.Update, new(new(0, -57), 10)));
            Render(window);
            Assert.False(years.CanScrollPrevious);
            if (nested) Assert.Equal(["host pre 57", "host post 32 20"], calls);
            else Assert.Empty(calls);
            Assert.Equal(first, picker.DisplayedMonth);
            Assert.True(MaterialScrollInput.RaisePan(cell, 7, PanPhase.End, new(default, 145)));
        }
        finally { window.Close(); }
    }

    private sealed class Trace(string name, float pre, float post, List<string> calls) : IMaterialNestedScrollConnection
    {
        public float OnPreScroll(Orientation axis, float available, bool isUserInput)
        {
            calls.Add($"{name} pre {available}");
            return pre;
        }
        public float OnPostScroll(Orientation axis, float consumed, float available, bool isUserInput)
        {
            calls.Add($"{name} post {consumed} {available}");
            return post;
        }
        public Task<float> OnPreFlingAsync(Orientation axis, float available, CancellationToken token) =>
            Task.FromResult(OnPreScroll(axis, available, false));
        public Task<float> OnPostFlingAsync(Orientation axis, float consumed, float available, CancellationToken token) =>
            Task.FromResult(OnPostScroll(axis, consumed, available, false));
    }

    private static void Send(Window window, HeadlessTouchInput touch, RawPointerEventType type, ulong time, double y)
    {
        touch.Send(time, type, new Point(60, y));
        Render(window);
    }

    private static ScrollViewer Viewer(Control child) => new()
    {
        Content = new StackPanel { Height = 900, Children = { child } },
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto
    };

    private static MotionTestWindow Show(Control content)
    {
        var window = new MotionTestWindow { Width = 160, Height = 240 };
        window.Styles.Add(new Avalonia.Themes.Fluent.FluentTheme());
        window.Styles.Add(new MaterialTheme());
        window.Content = new Grid { Children = { content } };
        window.Show();
        Render(window);
        if (content is ScrollViewer { Content: StackPanel panel } viewer)
        {
            Assert.IsType<SmoothScroll.Avalonia.Controls.ScrollViewerPresenter>(viewer.Presenter);
            Assert.True(viewer.Extent.Height > viewer.Viewport.Height);
            if (panel.Children[0] is ScrollField field) Assert.True(field.State?.PageSize > 0);
        }
        return window;
    }

    private static void Render(Window window)
    {
        for (var turn = 0; turn < 4; turn++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            using (window.CaptureRenderedFrame()) { }
        }
        Dispatcher.UIThread.RunJobs();
    }
}
