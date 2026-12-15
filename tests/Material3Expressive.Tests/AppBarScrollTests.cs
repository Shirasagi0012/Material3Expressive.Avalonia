using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.VisualTree;
using ComposeAnimation;
using ComposeAnimation.Runtime;
using Material3Expressive.Components;
using Material3Expressive.TestSupport;
using Material3Expressive.Styles;
using Xunit;

namespace Material3Expressive.Tests;

public class AppBarScrollTests
{
    [AvaloniaFact]
    public void CapturedMouseUsesArrangedMovementAndDropsHistoryWhenCancelled()
    {
        var target = new Border { Width = 200, Height = 160, Background = Avalonia.Media.Brushes.Transparent };
        var canvas = new Canvas { Children = { target } };
        var window = DialogTests.Show(canvas);
        var releases = new List<(float Velocity, bool Cancelled)>();
        var gesture = new AppBarVerticalGesture(() => true, () => { }, (delta, _) =>
        {
            Canvas.SetTop(target, delta);
            return new(0, delta);
        }, (v, _, cancelled) => releases.Add((v, cancelled)), directDrag: true);
        target.GestureRecognizers.Add(gesture);
        var mouse = new HeadlessMouseInput(window);
        try
        {
            using (window.CaptureRenderedFrame()) { }
            Assert.Same(target, window.InputHitTest(new(60, 100)));
            mouse.Send(100, "down", new(60, 100));
            mouse.Send(116, "move", new(60, 80));
            window.UpdateLayout();
            mouse.Send(132, "up", new(60, 80));
            Assert.InRange(releases.Single().Velocity, -.01f, .01f);
            Assert.False(releases[0].Cancelled);
            Canvas.SetTop(target, 0);
            window.UpdateLayout();
            mouse.Send(200, "down", new(60, 100));
            mouse.Send(216, "move", new(60, 80));
            gesture.Cancel();
            window.UpdateLayout();
            mouse.Send(232, "up", new(60, 80));
            Assert.Equal((0f, true), releases[1]);
            Assert.Equal(2, releases.Count);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ExplicitDispatch_ConsumesTopThenBodyThenBottom()
    {
        var top = new TopAppBarState(-64, -24);
        var bottom = new BottomAppBarState(-80);
        var scope = new AppBarScrollScope
        {
            TopScrollBehavior = new TopAppBarScrollBehavior(TopAppBarScrollMode.EnterAlways) { State = top },
            BottomScrollBehavior = new BottomAppBarScrollBehavior() { State = bottom },
        };
        Vector bodyInput = default;
        Vector Body(Vector delta) => bodyInput = delta;

        Assert.Equal(new Vector(0, -50), scope.DispatchScroll(new Vector(0, -50), Body));
        Assert.Equal(-64, top.HeightOffset);
        Assert.Equal(default, bodyInput);
        Assert.Equal(0, bottom.HeightOffset);
        scope.DispatchScroll(new Vector(0, -50), Body);
        Assert.Equal(new Vector(0, -50), bodyInput);
        Assert.Equal(-50, bottom.HeightOffset);
        Assert.Equal(-50, top.ContentOffset);
        scope.DispatchScroll(new Vector(0, 50), Body);
        Assert.Equal(-14, top.HeightOffset);
        Assert.Equal(default, bodyInput);
        Assert.Equal(-50, top.ContentOffset);
    }

    [AvaloniaFact]
    public void ExplicitDispatch_NestedScopesConsumeOnceInAncestorOrder()
    {
        var top = new TopAppBarState(-64, -24);
        var bottom = new BottomAppBarState(-80);
        var inner = new AppBarScrollScope
        {
            Child = new Border(),
            BottomScrollBehavior = new BottomAppBarScrollBehavior() { State = bottom },
        };
        var outer = new AppBarScrollScope
        {
            Child = inner,
            TopScrollBehavior = new TopAppBarScrollBehavior(TopAppBarScrollMode.EnterAlways) { State = top },
        };
        using var clock = new MotionTestClockScope();
        var window = Show(outer);
        try
        {
            Vector bodyInput = default;
            Vector Body(Vector delta) => bodyInput = delta;
            inner.DispatchScroll(new Vector(0, -50), Body);
            Assert.Equal(-64, top.HeightOffset);
            Assert.Equal(default, bodyInput);
            inner.DispatchScroll(new Vector(0, -50), Body);
            Assert.Equal(new Vector(0, -50), bodyInput);
            Assert.Equal(-50, bottom.HeightOffset);
            Assert.Equal(-50, top.ContentOffset);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void CustomViewportReturnsBothAxesAndConvertsSearchDistanceAtWindowDensity()
    {
        using var clock = new MotionTestClockScope();
        var state = new SearchBarScrollState(-64, 0, 0);
        var behavior = new SearchBarScrollBehavior(state);
        var scope = new AppBarScrollScope { SearchScrollBehavior = behavior, Child = new Border() };
        var window = Show(scope);
        try
        {
            window.SetRenderScaling(2);
            var consumed = scope.DispatchScroll(new Vector(6, -20), remaining =>
            {
                Assert.Equal(new Vector(6, 0), remaining);
                return new Vector(3, 0);
            });
            Assert.Equal(new Vector(3, -20), consumed);
            Assert.Equal(-10, state.ScrollOffset);
            behavior.CanScroll = false;
            consumed = scope.DispatchScroll(new Vector(0, -80), _ => new Vector(0, -24));
            Assert.Equal(new Vector(0, -24), consumed);
            Assert.Equal(-10, state.ScrollOffset);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task RebuildingTheScopeWhileTheBodyConsumesVelocity_PreservesPostFlingSnap()
    {
        using var clock = new MotionTestClockScope();
        var state = new TopAppBarState(-64, -20, -30);
        var scope = new AppBarScrollScope
        {
            Child = new Border(),
            TopScrollBehavior = new TopAppBarScrollBehavior(TopAppBarScrollMode.EnterAlways)
            {
                State = state, SnapAnimationSpec = new TweenSpec<float>(TimeSpan.FromMilliseconds(100))
            }
        };
        var window = Show(scope);
        try
        {
            var body = new TaskCompletionSource<Vector>();
            var release = scope.DispatchFlingAsync(new Vector(3, 10), (_, _) => body.Task);
            await AnimationScope.Get(scope).Diagnostics.EndAsync();
            body.SetResult(new Vector(3, 10));
            for (var i = 0; i < 12; i++) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.True(release.IsCompleted);
            Assert.Equal(new Vector(3, 10), await release);
            Assert.Equal(0, state.HeightOffset);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task ReplacingAnOuterBehaviorCancelsAnInnerCustomViewportFlingBeforePostScroll()
    {
        using var clock = new MotionTestClockScope();
        var state = new TopAppBarState(-64, -20, -30);
        var inner = new AppBarScrollScope { Child = new Border() };
        var outer = new AppBarScrollScope
        {
            Child = inner,
            TopScrollBehavior = new TopAppBarScrollBehavior(TopAppBarScrollMode.EnterAlways) { State = state }
        };
        var window = Show(outer);
        try
        {
            var finished = new TaskCompletionSource<Vector>();
            var fling = inner.DispatchFlingAsync(new Vector(6, 10), (_, _) => finished.Task);
            outer.TopScrollBehavior = null;
            finished.SetResult(new Vector(3, 0));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fling);
            Assert.Equal(-20, state.HeightOffset);
            Assert.Equal(-30, state.ContentOffset);
        }
        finally { window.Close(); }
    }

    private static Window Show(Control control)
    {
        var window = new MotionTestWindow { Width = 300, Height = 240 };
        window.Styles.Add(new MaterialTheme());
        window.Content = control;
        window.Show();
        window.UpdateLayout();
        using (window.CaptureRenderedFrame()) { }
        return window;
    }

    [AvaloniaFact]
    public async Task RawTouch_BarDrag_Snaps_AndNewPressCancelsSnap()
    {
        var state = new TopAppBarState();
        var behavior = new TopAppBarScrollBehavior(TopAppBarScrollMode.ExitUntilCollapsed) { State = state };
        var bar = new MediumTopAppBar { ScrollBehavior = behavior };
        var scope = new AppBarScrollScope { TopScrollBehavior = behavior, Child = new Scaffold { TopBar = bar } };
        using var clock = new MotionTestClockScope(); var window = Show(scope);
        using var touch = new HeadlessTouchInput(window);
        void Send(ulong time, RawPointerEventType type, double y) => touch.Send(time, type, new Point(200, y));
        try
        {
            using (window.CaptureRenderedFrame()) { } Send(100, RawPointerEventType.TouchBegin, 90); Send(116, RawPointerEventType.TouchUpdate, 58);
            Assert.True(state.HeightOffset == -14, $"offset={state.HeightOffset}; limit={state.HeightOffsetLimit}; bounds={bar.Bounds}; hit={window.InputHitTest(new Point(200, 90))}"); // Compose draggable's 18dp touch slop
            Send(200, RawPointerEventType.TouchEnd, 58); // pause removes release velocity; snap remains
            clock.SendFrame(TimeSpan.Zero); clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); window.UpdateLayout(); Assert.True(state.HeightOffset > -14);
            Send(216, RawPointerEventType.TouchBegin, 50); var interrupted = state.HeightOffset;
            clock.AdvanceBy(TimeSpan.FromMilliseconds(100)); window.UpdateLayout(); Assert.Equal(interrupted, state.HeightOffset);
            Send(232, RawPointerEventType.TouchCancel, 50);
            Assert.Null(MotionTestClockScope.Error(bar));
            await Task.CompletedTask;
        }
        finally { window.Close(); }
    }
}
