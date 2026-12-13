using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Interactivity;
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
