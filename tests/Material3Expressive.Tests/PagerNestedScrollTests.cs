using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Material3Expressive.Foundation.Input;
using Avalonia.Threading;
using Material3Expressive.Components;
using Material3Expressive.Styles;
using Xunit;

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
            using var touch = new TouchDevice();
            clock.SendFrame(TimeSpan.Zero);
            var path = new List<string>();
            void Record(object? sender, PointerEventArgs e) =>
                path.Add($"{e.Timestamp} {e.Source?.GetType().Name} captured={e.Pointer.Captured?.GetType().Name} " +
                         $"handled={e.Handled} scrolled={viewer.Offset.Y} child={state.OffsetFraction}");
            window.AddHandler(InputElement.PointerPressedEvent, Record, RoutingStrategies.Bubble, true);
            window.AddHandler(InputElement.PointerMovedEvent, Record, RoutingStrategies.Bubble, true);
            Send(window, touch, RawPointerEventType.TouchBegin, 100, 140);
            Send(window, touch, RawPointerEventType.TouchUpdate, 116, 140 - firstMove);
            Send(window, touch, RawPointerEventType.TouchUpdate, 132, 94);
            Send(window, touch, RawPointerEventType.TouchUpdate, 148, 90);
            // Only the child's 18 DIP slop is deducted. Neither the full 50
            // nor any of the remaining 32 DIP should reach the outer viewer.
            Assert.True(state.IsScrollInProgress, string.Join(Environment.NewLine, path));
            Assert.Equal(32, Math.Round(state.OffsetFraction * state.PageSize));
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
            using var touch = new TouchDevice();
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

    private static void Send(Window window, TouchDevice touch, RawPointerEventType type, ulong time, double y)
    {
        window.PlatformImpl!.Input!(new RawTouchEventArgs(touch, time,
            (IInputRoot)window.PlatformImpl.GetType().GetProperty("InputRoot")!.GetValue(window.PlatformImpl)!,
            type, new Point(60, y), RawInputModifiers.None, 1));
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
