using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Input;
using Material3Expressive.Styles;
using Xunit;
using Material3Expressive.TestSupport;

namespace Material3Expressive.Tests;

public class PullToRefreshBoxTests
{
    [AvaloniaTheory]
    [InlineData(100, 0)]
    [InlineData(230, 1)]
    public void TouchCancellationSettlesThePullWithZeroVelocity(double endY, int expectedRequests)
    {
        using var clock = new MotionTestClockScope();
        var (window, box, viewer) = Show();
        using var touch = new HeadlessTouchInput(window);
        var requests = 0;
        box.RefreshRequested += (_, _) => requests++;
        try
        {
            clock.SendFrame(TimeSpan.Zero);
            touch.Send(100, RawPointerEventType.TouchBegin, new(60, 30));
            touch.Send(116, RawPointerEventType.TouchUpdate, new(60, endY)); Render(window);
            Assert.True(box.ActualState.DistanceFraction > 0);
            touch.Send(132, RawPointerEventType.TouchCancel, new(60, endY)); Render(window);
            Assert.Equal(expectedRequests, requests);
            Frames(clock, window, 16, 1008);
            Assert.Equal(0, box.ActualState.DistanceFraction);
            Assert.Equal(0, viewer.Offset.Y);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(2)]
    public void FirstTouchMovementConsumesOnlyCoreSlopAndDisconnectRestoresPresenterPolicy(double density)
    {
        using var clock = new MotionTestClockScope();
        var (window, box, viewer) = Show(density);
        using var touch = new HeadlessTouchInput(window);
        try
        {
            var presenter = Assert.IsType<SmoothScroll.Avalonia.Controls.ScrollViewerPresenter>(viewer.Presenter);
            Assert.Equal(18d, presenter.VerticalTouchSlop);
            touch.Send(100, RawPointerEventType.TouchBegin, new(60, 30));
            touch.Send(116, RawPointerEventType.TouchUpdate, new(60, 100)); Render(window);
            // Core vertical touch slop: (70 - 18) * dragMultiplier(.5) / threshold(80).
            Assert.Equal(.325f, box.ActualState.DistanceFraction);
            Assert.Equal(0, viewer.Offset.Y);
            touch.Send(132, RawPointerEventType.TouchCancel, new(60, 100)); Render(window);
            box.Content = null; Render(window);
            Assert.False(box.IsScrollConnected);
            Assert.Null(presenter.VerticalTouchSlop);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(2)]
    public void RealTouchPullAtStartRequestsRefreshAndCompletes(double density)
    {
        using var clock = new MotionTestClockScope();
        var (window, box, viewer) = Show(density);
        using var touch = new HeadlessTouchInput(window);
        var requests = 0;
        box.RefreshRequested += (_, _) => { requests++; box.IsRefreshing = true; };
        try
        {
            Assert.True(box.IsScrollConnected, $"template={box.Template}, presenter={viewer.Presenter}, visuals={string.Join(';', box.GetVisualDescendants().Select(v => v.GetType().Name))}");
            clock.SendFrame(TimeSpan.Zero);
            touch.Send(100, RawPointerEventType.TouchBegin, new(60, 30));
            touch.Send(108, RawPointerEventType.TouchUpdate, new(60, 40));
            touch.Send(116, RawPointerEventType.TouchUpdate, new(60, 100));
            touch.Send(132, RawPointerEventType.TouchUpdate, new(60, 170));
            touch.Send(148, RawPointerEventType.TouchUpdate, new(60, 230));
            Render(window);
            Assert.Equal(0, viewer.Offset.Y);
            Assert.True(box.ActualState.DistanceFraction > 1);
            Assert.Equal(0, requests);
            touch.Send(164, RawPointerEventType.TouchEnd, new(60, 230));
            Render(window);
            Assert.Equal(1, requests);
            Frames(clock, window, 16, 1008);
            Assert.Equal(1, box.ActualState.DistanceFraction);
            box.IsRefreshing = false;
            Frames(clock, window, 1024, 2016);
            Assert.Equal(0, box.ActualState.DistanceFraction);
            Assert.Equal(0, viewer.Offset.Y);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaFact]
    public void BodyConsumesBeforePullAndUpwardPreScrollRetractsBeforeBody()
    {
        using var clock = new MotionTestClockScope();
        var (window, box, viewer) = Show();
        using var touch = new HeadlessTouchInput(window);
        try
        {
            viewer.Offset = new Vector(0, 60); Render(window);
            touch.Send(100, RawPointerEventType.TouchBegin, new(60, 40));
            touch.Send(108, RawPointerEventType.TouchUpdate, new(60, 52));
            touch.Send(116, RawPointerEventType.TouchUpdate, new(60, 80)); Render(window);
            Assert.True(viewer.Offset.Y < 60);
            Assert.Equal(0, box.ActualState.DistanceFraction);
            touch.Send(132, RawPointerEventType.TouchUpdate, new(60, 200)); Render(window);
            Assert.Equal(0, viewer.Offset.Y);
            Assert.True(box.ActualState.DistanceFraction > 0);
            touch.Send(148, RawPointerEventType.TouchUpdate, new(60, 160)); Render(window);
            Assert.Equal(0, viewer.Offset.Y);
            touch.Send(164, RawPointerEventType.TouchUpdate, new(60, 40)); Render(window);
            Assert.Equal(0, box.ActualState.DistanceFraction);
            Assert.True(viewer.Offset.Y > 0);
            touch.Send(180, RawPointerEventType.TouchCancel, new(60, 40)); Render(window);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void RefreshEnabledGatesPullWithoutDisablingContentAndReplacementReleasesOldState()
    {
        using var clock = new MotionTestClockScope();
        var (window, box, viewer) = Show();
        using var touch = new HeadlessTouchInput(window);
        try
        {
            box.RefreshEnabled = false;
            touch.Send(100, RawPointerEventType.TouchBegin, new(60, 30));
            touch.Send(116, RawPointerEventType.TouchUpdate, new(60, 230)); Render(window);
            Assert.Equal(0, box.ActualState.DistanceFraction);
            Assert.True(viewer.IsEffectivelyEnabled);
            touch.Send(132, RawPointerEventType.TouchEnd, new(60, 230)); Render(window);
            box.RefreshEnabled = true;
            var previous = box.ActualState;
            box.State = new PullToRefreshState(); Render(window);
            Assert.NotSame(previous, box.ActualState);
            Assert.Same(box.ActualState, Assert.IsType<PullToRefreshIndicator>(box.ActualIndicator).State);
            window.Content = null; Render(window);
            Assert.False(box.IsScrollConnected);
            window.Content = box; Render(window);
            Assert.True(box.IsScrollConnected);
            Assert.Equal(0, box.ActualState.DistanceFraction);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void AmbiguousViewportsDisconnectAndSingleReplacementReconnects()
    {
        using var clock = new MotionTestClockScope();
        var (window, box, first) = Show();
        try
        {
            box.Content = null;
            var second = Viewer();
            var grid = new Grid { Children = { first, second } };
            box.Content = grid; Render(window);
            Assert.False(box.IsScrollConnected);
            grid.Children.Remove(first); Render(window);
            Assert.True(box.IsScrollConnected);
            second.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled; Render(window);
            Assert.False(box.IsScrollConnected);
            second.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden; Render(window);
            Assert.True(box.IsScrollConnected);
            second.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto; Render(window);
            Assert.False(box.IsScrollConnected);
            second.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled; Render(window);
            Assert.True(box.IsScrollConnected);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)] [InlineData(true)]
    public void ScaffoldAppBarAndPullShareThePhysicalViewport(bool zoom)
    {
        using var clock = new MotionTestClockScope();
        var viewer = Viewer();
        var box = new PullToRefreshBox { Content = viewer };
        var topState = new TopAppBarState();
        var bar = new TopAppBar { ScrollBehavior = new TopAppBarScrollBehavior(TopAppBarScrollMode.EnterAlways)
            { State = topState, SnapAnimationSpec = null, FlingAnimationSpec = null } };
        var scaffold = new Scaffold { TopBar = bar };
        var body = new Border { Child = box };
        body.Bind(Border.WidthProperty, new Avalonia.Data.Binding("Bounds.Width") { Source = scaffold });
        body.Bind(Border.HeightProperty, new Avalonia.Data.Binding("Bounds.Height") { Source = scaffold });
        body.Bind(Border.PaddingProperty, scaffold.GetObservable(Scaffold.ContentPaddingProperty));
        scaffold.Content = body;
        var window = new MotionTestWindow { Width = 240, Height = 320 };
        window.Styles.Add(new MaterialTheme()); window.Content = scaffold; window.Show(); Render(window);
        using var touch = new HeadlessTouchInput(window);
        try
        {
            Assert.True(box.IsScrollConnected);
            if (zoom)
            {
                var presenter = Assert.IsType<SmoothScroll.Avalonia.Controls.ScrollViewerPresenter>(viewer.Presenter);
                presenter.IsZoomEnabled = true;
                var point = viewer.TranslatePoint(new Point(60, 80), window)!.Value;
                window.MouseWheel(point, new Vector(0, 1), RawInputModifiers.Control);
                Render(window);
                Assert.True(presenter.ZoomFactor > 1);
                Assert.True(viewer.Offset.Y > 0);
                Assert.Equal(0, topState.HeightOffset);
                Assert.Equal(0, box.ActualState.DistanceFraction);
                viewer.Offset = default;
                Render(window);
            }
            var start = viewer.TranslatePoint(new Point(60, 160), window)!.Value.Y;
            touch.Send(100, RawPointerEventType.TouchBegin, new(60, start));
            touch.Send(108, RawPointerEventType.TouchUpdate, new(60, start - 12));
            touch.Send(116, RawPointerEventType.TouchUpdate, new(60, start - 60));
            touch.Send(132, RawPointerEventType.TouchUpdate, new(60, start - 120)); Render(window);
            Assert.True(topState.HeightOffset < 0);
            Assert.True(viewer.Offset.Y > 0);
            Assert.Equal(0, box.ActualState.DistanceFraction);
            touch.Send(148, RawPointerEventType.TouchCancel, new(60, start - 120)); Render(window);

            var physical = Assert.IsType<SmoothScroll.Avalonia.Controls.ScrollViewerPresenter>(viewer.Presenter);
            MaterialScrollInput.SetNestedScrollEnabled(viewer, false);
            Render(window);
            Assert.False(box.IsScrollConnected);
            Assert.Null(physical.VerticalTouchSlop);
            viewer.ClearValue(MaterialScrollInput.NestedScrollEnabledProperty);
            Render(window);
            Assert.True(box.IsScrollConnected);

            // Removing just the AppBar must not reset the shared gesture policy.
            bar.ScrollBehavior = null; Render(window);
            Assert.True(box.IsScrollConnected);
            Assert.Equal(18d, physical.VerticalTouchSlop);
            box.Content = null; Render(window);
            Assert.Null(physical.VerticalTouchSlop);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void StandaloneHostOwnsOnlyItsBodyAndDoesNotCompeteWithAnEnclosingBox()
    {
        using var clock = new MotionTestClockScope();
        var viewer = Viewer();
        var inner = new PullToRefreshHost { Content = viewer, RefreshThreshold = 45 };
        var outer = new PullToRefreshBox { Content = inner };
        var window = new MotionTestWindow { Width = 240, Height = 320 };
        window.Styles.Add(new MaterialTheme());
        window.Content = outer;
        window.Show();
        window.SetRenderScaling(1);
        using var touch = new HeadlessTouchInput(window);
        try
        {
            Render(window);
            Assert.True(inner.IsScrollConnected, string.Join(", ", outer.GetVisualDescendants().Select(v => v.GetType().Name)));
            Assert.False(outer.IsScrollConnected);
            Assert.Empty(inner.GetVisualDescendants().OfType<PullToRefreshIndicatorBox>());
            var requests = 0;
            inner.RefreshRequested += (_, _) => requests++;
            touch.Send(100, RawPointerEventType.TouchBegin, new(60, 30));
            touch.Send(116, RawPointerEventType.TouchUpdate, new(60, 95));
            touch.Send(132, RawPointerEventType.TouchUpdate, new(60, 155));
            Render(window);
            Assert.True(inner.ActualState.DistanceFraction > 1);
            Assert.Equal(0, outer.ActualState.DistanceFraction);
            touch.Send(148, RawPointerEventType.TouchEnd, new(60, 155));
            Render(window);
            Assert.Equal(1, requests);
            inner.Content = null;
            outer.Content = viewer;
            Render(window);
            Assert.False(inner.IsScrollConnected);
            Assert.True(outer.IsScrollConnected);
        }
        finally { window.Close(); }
    }

    private static ScrollViewer Viewer() => new()
    {
        Content = new Border { Height = 1200, Background = Brushes.LightBlue },
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
        IsScrollInertiaEnabled = false
    };

    private static (MotionTestWindow Window, PullToRefreshBox Box, ScrollViewer Viewer) Show(double density = 1)
    {
        var viewer = Viewer();
        var box = new PullToRefreshBox { Content = viewer };
        var window = new MotionTestWindow { Width = 240, Height = 320 };
        window.Styles.Add(new MaterialTheme()); window.Content = box; window.Show(); window.SetRenderScaling(density); Render(window);
        return (window, box, viewer);
    }

    private static void Render(Window window)
    {
        for (var turn = 0; turn < 4; turn++)
        {
            Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            using (window.CaptureRenderedFrame()) { }
        }
        Dispatcher.UIThread.RunJobs();
    }

    private static void Frames(MotionTestClockScope clock, Window window, int start, int end)
    {
        for (var ms = start; ms <= end; ms += 16) { clock.SendFrame(TimeSpan.FromMilliseconds(ms)); Render(window); }
    }
}
