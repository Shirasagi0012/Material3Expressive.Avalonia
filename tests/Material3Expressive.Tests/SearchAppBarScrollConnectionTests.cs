using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input.Raw;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ComposeAnimation.Runtime;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Input;
using Material3Expressive.Foundation.Rendering;
using Material3Expressive.Styles;
using Material3Expressive.TestSupport;
using SmoothScroll.Avalonia.Controls;
using Xunit;

namespace Material3Expressive.Tests;

public class SearchAppBarScrollConnectionTests
{
    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(2)]
    public void StandardScaffold_AutomaticallyConnectsSearchAndPreservesWholePreConsumption(double density)
    {
        using var clock = new MotionTestClockScope();
        var scene = Show();
        try
        {
            scene.Window.SetRenderScaling(density); Render(scene.Window);
            var connection = Connection(scene.Screen)!;
            Assert.True(connection.IsConnected);
            var tracker = connection.Tracker!;
            tracker.ApplyVerticalScrollDelta(20); Render(scene.Window);
            Assert.Equal(-20, scene.Behavior.State.ScrollOffset);
            Assert.Equal(0, scene.Viewer.Offset.Y);
            tracker.ApplyVerticalScrollDelta(100); Render(scene.Window);
            Assert.Equal(-64, scene.Behavior.State.ScrollOffset);
            Assert.Equal(0, scene.Viewer.Offset.Y); // The edge-crossing input is wholly consumed.
            tracker.ApplyVerticalScrollDelta(40); Render(scene.Window);
            Assert.Equal(40, scene.Viewer.Offset.Y);
            Assert.Equal(-40, scene.Behavior.State.ContentOffset);
            tracker.ApplyVerticalScrollDelta(-12); Render(scene.Window);
            Assert.Equal(-52, scene.Behavior.State.ScrollOffset);
            Assert.Equal(40, scene.Viewer.Offset.Y);
            Assert.Equal(12, scene.Screen.ContentPadding.Top);
            Assert.Equal(388, scene.Viewer.Viewport.Height);
            Assert.Equal(-52, connection.LastSnapshot.TopCollapsed * -1);
            Assert.Null(scene.Window.MotionRoot.Diagnostics.LastError);
        }
        finally { scene.Window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(2)]
    public void FirstTouchMoveDispatchesTheRemainderAndRestoresTheOriginalSlop(double density)
    {
        using var clock = new MotionTestClockScope();
        var scene = Show();
        using var touch = new HeadlessTouchInput(scene.Window);
        try
        {
            scene.Window.SetRenderScaling(density); Render(scene.Window);
            var presenter = Assert.IsType<ScrollViewerPresenter>(scene.Viewer.Presenter);
            Assert.Equal(18d, presenter.VerticalTouchSlop);
            touch.Send(16, RawPointerEventType.TouchBegin, new(200, 250));
            touch.Send(32, RawPointerEventType.TouchUpdate, new(200, 226)); Render(scene.Window);
            Assert.Equal(-6, scene.Behavior.State.ScrollOffset);
            Assert.Equal(0, scene.Viewer.Offset.Y);
            touch.Send(48, RawPointerEventType.TouchEnd, new(200, 226)); Render(scene.Window);
            scene.Bar.ScrollBehavior = null; Render(scene.Window);
            Assert.Null(presenter.VerticalTouchSlop);

            presenter.VerticalTouchSlop = 12;
            scene.Bar.ScrollBehavior = new SearchBarScrollBehavior(); Render(scene.Window);
            Assert.True(Connection(scene.Screen)!.IsConnected);
            Assert.Equal(12d, presenter.VerticalTouchSlop);
            scene.Bar.ScrollBehavior = null; Render(scene.Window);
            Assert.Equal(12d, presenter.VerticalTouchSlop);
        }
        finally { scene.Window.Close(); }
    }

    [AvaloniaFact]
    public void ReverseLayout_ObservesBodyAndConsumesDownwardRemainder()
    {
        using var clock = new MotionTestClockScope();
        var scene = Show(reverse: true);
        try
        {
            var tracker = Connection(scene.Screen)!.Tracker!;
            tracker.ApplyVerticalScrollDelta(20); Render(scene.Window);
            Assert.Equal(-20, scene.Behavior.State.ScrollOffset);
            Assert.Equal(20, scene.Viewer.Offset.Y);
            Assert.Equal(0, scene.Behavior.State.ContentOffset);
            tracker.ApplyVerticalScrollDelta(-100); Render(scene.Window);
            Assert.Equal(0, scene.Behavior.State.ScrollOffset);
            Assert.Equal(0, scene.Viewer.Offset.Y);
            Assert.Equal(80, scene.Behavior.State.ContentOffset);
            tracker.CompleteVerticalScroll(); Render(scene.Window);
            Assert.Equal(80, scene.Behavior.State.ContentOffset); // Search has no AppBar idle reset.
        }
        finally { scene.Window.Close(); }
    }

    [AvaloniaFact]
    public void CanScrollAndBehaviorReplacement_UpdateLiveConnectionAndReleaseOldState()
    {
        using var clock = new MotionTestClockScope();
        var scene = Show();
        try
        {
            var original = Connection(scene.Screen)!;
            scene.Behavior.CanScroll = false; Render(scene.Window);
            original.Tracker!.ApplyVerticalScrollDelta(30); Render(scene.Window);
            Assert.Equal(30, scene.Viewer.Offset.Y);
            Assert.Equal(0, scene.Behavior.State.ScrollOffset);
            scene.Behavior.CanScroll = true; Render(scene.Window);
            original.Tracker!.ApplyVerticalScrollDelta(20); Render(scene.Window);
            Assert.Equal(-20, scene.Behavior.State.ScrollOffset);
            var replacement = new SearchBarScrollBehavior();
            scene.Bar.ScrollBehavior = replacement; Render(scene.Window);
            Assert.False(original.IsConnected);
            var next = Connection(scene.Screen)!;
            Assert.NotSame(original, next);
            next.Tracker!.ApplyVerticalScrollDelta(12); Render(scene.Window);
            Assert.Equal(-12, replacement.State.ScrollOffset);
            Assert.Equal(-20, scene.Behavior.State.ScrollOffset);
            scene.Bar.ScrollBehavior = null; Render(scene.Window);
            Assert.False(next.IsConnected);
            Assert.Null(Connection(scene.Screen));
        }
        finally { scene.Window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("finish")]
    [InlineData("interrupt")]
    [InlineData("replace")]
    [InlineData("disable")]
    [InlineData("manual")]
    public void ConnectedPostFlingUsesTheSearchSpecAndCancelsStaleFrames(string action)
    {
        using var clock = new MotionTestClockScope();
        var scene = Show();
        using var touch = new HeadlessTouchInput(scene.Window);
        try
        {
            var behavior = new SearchBarScrollBehavior(new(), new TweenSpec<float>(TimeSpan.FromMilliseconds(160),
                easing: new Avalonia.Animation.Easings.LinearEasing()));
            scene.Bar.ScrollBehavior = behavior; Render(scene.Window);
            Assert.True(Connection(scene.Screen)!.IsConnected);
            touch.Send(16, RawPointerEventType.TouchBegin, new(200, 250));
            touch.Send(32, RawPointerEventType.TouchUpdate, new(200, 212)); Render(scene.Window);
            touch.Send(160, RawPointerEventType.TouchEnd, new(200, 212)); Render(scene.Window);
            clock.SendFrame(TimeSpan.FromMilliseconds(160)); Render(scene.Window);
            Assert.Equal(-20, behavior.State.ScrollOffset);
            clock.SendFrame(TimeSpan.FromMilliseconds(240)); Render(scene.Window);
            Assert.Equal(-10, behavior.State.ScrollOffset);
            Assert.Equal(54, scene.Screen.ContentPadding.Top);
            switch (action)
            {
                case "interrupt": touch.Send(245, RawPointerEventType.TouchBegin, new(200, 250)); break;
                case "replace": scene.Bar.ScrollBehavior = new SearchBarScrollBehavior(); break;
                case "disable": behavior.CanScroll = false; break;
                case "manual": MaterialScrollInput.SetNestedScrollEnabled(scene.Viewer, false); break;
            }
            Render(scene.Window);
            clock.SendFrame(TimeSpan.FromMilliseconds(320)); Render(scene.Window);
            Assert.Equal(action is "interrupt" or "replace" or "manual" ? -10 : 0, behavior.State.ScrollOffset);
            Assert.Equal(action is "interrupt" or "manual" ? 54 : 64, scene.Screen.ContentPadding.Top);
            Assert.Equal(0, scene.Viewer.Offset.Y);
            Assert.Null(scene.Window.MotionRoot.Diagnostics.LastError);
        }
        finally { scene.Window.Close(); }
        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaFact]
    public void NestedScrollOptOutLeavesNativeInputAndResumesOnlyOnce()
    {
        using var clock = new MotionTestClockScope();
        var scene = Show();
        try
        {
            var presenter = Assert.IsType<ScrollViewerPresenter>(scene.Viewer.Presenter);
            MaterialScrollInput.SetNestedScrollEnabled(scene.Screen, false);
            Render(scene.Window);
            Assert.False(Connection(scene.Screen)!.IsConnected);
            Assert.Null(presenter.VerticalTouchSlop);
            scene.Window.MouseWheel(new Point(200, 200), new Vector(0, -1)); Render(scene.Window);
            Assert.True(scene.Viewer.Offset.Y > 0);
            Assert.Equal(0, scene.Behavior.State.ScrollOffset);
            MaterialScrollInput.SetNestedScrollEnabled(scene.Viewer, true);
            Render(scene.Window);
            var connection = Connection(scene.Screen)!;
            Assert.True(connection.IsConnected);
            Assert.Equal(18, presenter.VerticalTouchSlop);
            connection.Tracker!.ApplyVerticalScrollDelta(12); Render(scene.Window);
            Assert.Equal(-12, scene.Behavior.State.ScrollOffset);
            scene.Viewer.ClearValue(MaterialScrollInput.NestedScrollEnabledProperty); Render(scene.Window);
            Assert.False(connection.IsConnected);
            Assert.Null(presenter.VerticalTouchSlop);
            Assert.Null(scene.Window.MotionRoot.Diagnostics.LastError);
        }
        finally { scene.Window.Close(); }
    }

    [AvaloniaFact]
    public void NativeWheelConnects_AndNestedViewerRetainsItsOwnInput()
    {
        using var clock = new MotionTestClockScope();
        var scene = Show();
        try
        {
            var inner = new ScrollViewer { Height = 100, IsScrollInertiaEnabled = false,
                Content = new Border { Height = 600 }, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden };
            scene.Viewer.Content = new StackPanel { Children = { inner, new Border { Height = 1200 } } };
            Render(scene.Window);
            scene.Window.MouseWheel(inner.TranslatePoint(new Point(20, 20), scene.Window)!.Value, new Vector(0, -1));
            Render(scene.Window);
            Assert.True(inner.Offset.Y > 0);
            Assert.Equal(0, scene.Viewer.Offset.Y);
            Assert.Equal(0, scene.Behavior.State.ScrollOffset);
            scene.Window.MouseWheel(scene.Viewer.TranslatePoint(new Point(20, 150), scene.Window)!.Value, new Vector(0, -1));
            Render(scene.Window);
            Assert.True(scene.Behavior.State.ScrollOffset < 0);
            Assert.Null(scene.Window.MotionRoot.Diagnostics.LastError);
        }
        finally { scene.Window.Close(); }
    }

    private static AppBarSmoothScrollConnection? Connection(Scaffold scaffold)
    {
        var scope = scaffold.GetVisualDescendants().OfType<AppBarScrollScope>().Single();
        return scope.Connection;
    }

    private static (MotionTestWindow Window, Scaffold Screen, ScrollViewer Viewer, AppBarWithSearch Bar, SearchBarScrollBehavior Behavior) Show(bool reverse = false)
    {
        var behavior = new SearchBarScrollBehavior { ReverseLayout = reverse };
        var bar = new AppBarWithSearch { InputField = new Border { Height = 56 }, ScrollBehavior = behavior };
        var viewer = new ScrollViewer { IsScrollInertiaEnabled = false,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            Content = new Border { Height = 1200, Background = Brushes.LightGray } };
        var screen = new Scaffold { TopBar = bar };
        var body = new Border { Child = viewer };
        body.Bind(Border.WidthProperty, new Binding("Bounds.Width") { Source = screen });
        body.Bind(Border.HeightProperty, new Binding("Bounds.Height") { Source = screen });
        body.Bind(Border.PaddingProperty, screen.GetObservable(Scaffold.ContentPaddingProperty));
        body.Bind(MaterialWindowInsets.ConsumePaddingProperty, screen.GetObservable(Scaffold.ContentPaddingProperty));
        screen.Content = body;
        var window = new MotionTestWindow { Width = 400, Height = 400, WindowDecorations = WindowDecorations.None };
        window.Styles.Add(new MaterialTheme()); window.Content = screen; window.Show(); Render(window);
        return (window, screen, viewer, bar, behavior);
    }

    private static void Render(Window window)
    {
        for (var i = 0; i < 6; i++)
        {
            window.UpdateLayout(); Dispatcher.UIThread.RunJobs();
            using (window.CaptureRenderedFrame()) { }
        }
    }
}
