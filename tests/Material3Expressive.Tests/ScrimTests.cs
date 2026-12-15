using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Media;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Interaction;
using Material3Expressive.TestSupport;
using Xunit;

namespace Material3Expressive.Tests;

public class ScrimTests
{
    [AvaloniaFact]
    public void NullColorOmitsLayoutAndActionButTransparentColorStillAcceptsClicks()
    {
        using var clock = new MotionTestClockScope();
        var scrim = new Scrim { Color = null }; var clicks = 0; scrim.Click += (_, _) => clicks++;
        var window = DialogTests.Show(scrim);
        try
        {
            Assert.Equal(default, scrim.DesiredSize); Click(window, new Point(20, 20)); Assert.Equal(0, clicks);
            scrim.Color = Colors.Transparent; scrim.Alpha = 0; window.UpdateLayout();
            Assert.Equal(window.ClientSize, scrim.DesiredSize); Click(window, new Point(20, 20)); Assert.Equal(1, clicks);
            Assert.False(scrim.Focusable);
        }
        finally { window.Close(); }
    }
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void GestureMayTravelInsideButLeavingBoundsCancelsPermanently(bool leave)
    {
        using var clock = new MotionTestClockScope(); var scrim = new Scrim(); var clicks = 0; scrim.Click += (_, _) => clicks++;
        var window = DialogTests.Show(new Border { Padding = new Thickness(20), Child = scrim });
        try
        {
            window.MouseDown(new Point(30, 30), MouseButton.Left);
            window.MouseMove(leave ? new Point(5, 5) : new Point(300, 200));
            window.MouseMove(new Point(40, 40)); window.MouseUp(new Point(40, 40), MouseButton.Left);
            Assert.Equal(leave ? 0 : 1, clicks);
            Click(window, new Point(40, 40)); Assert.Equal(leave ? 1 : 2, clicks);
        }
        finally { window.Close(); }
    }
    [AvaloniaFact]
    public void DisablingActionDuringPressCancelsAndPeerTracksSemantics()
    {
        using var clock = new MotionTestClockScope(); var scrim = new Scrim(); var clicks = 0; scrim.Click += (_, _) => clicks++;
        AutomationProperties.SetName(scrim, "Close sheet");
        var window = DialogTests.Show(scrim);
        try
        {
            var peer = ControlAutomationPeer.CreatePeerForElement(scrim)!;
            Assert.Equal("Close sheet", peer.GetName()); Assert.True(peer.IsControlElement());
            window.MouseDown(new Point(30, 30), MouseButton.Left); scrim.IsDismissEnabled = false;
            scrim.IsDismissEnabled = true; window.MouseUp(new Point(30, 30), MouseButton.Left); Assert.Equal(0, clicks);
            ((IInvokeProvider)peer).Invoke(); Assert.Equal(1, clicks);
            scrim.IsDismissEnabled = false; Assert.False(peer.IsControlElement());
            ((IInvokeProvider)peer).Invoke(); Click(window, new Point(30, 30)); Assert.Equal(1, clicks);
            scrim.IsDismissEnabled = true; scrim.Color = null; Assert.False(peer.IsContentElement());
        }
        finally { window.Close(); }
    }
    [AvaloniaFact]
    public void DecorativeScrimDoesNotInterceptBackgroundPointerInput()
    {
        using var clock = new MotionTestClockScope(); var scrim = new Scrim { IsDismissEnabled = false };
        var button = new Button { HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Stretch };
        var clicks = 0; button.Click += (_, _) => clicks++;
        var window = DialogTests.Show(new Grid { Children = { button, scrim } });
        try
        {
            Assert.False(scrim.IsHitTestVisible);
            Click(window, button.Bounds.Center); Assert.Equal(1, clicks);
        }
        finally { window.Close(); }
    }
    [AvaloniaTheory]
    [InlineData(76, 1)]
    [InlineData(75, 0)]
    [InlineData(124, 1)]
    [InlineData(125, 0)]
    public void CompactTouchIncludesBothEdgesWithoutChangingMouseOrLayout(int x, int expected)
    {
        using var clock = new MotionTestClockScope();
        var scrim = new Scrim { Width = 20, Height = 20 };
        MaterialInteractiveSize.SetMinimum(scrim, 0);
        var clicks = 0;
        scrim.Click += (_, _) => clicks++;
        var window = DialogTests.Show(scrim, height: 200, width: 200);
        using var touch = new HeadlessTouchInput(window);
        try
        {
            using var frame = window.CaptureRenderedFrame();
            Assert.Equal(new Rect(90, 90, 20, 20), scrim.Bounds);
            var point = new Point(x, 100);
            Click(window, point);
            Assert.Equal(0, clicks);
            touch.Send(100, RawPointerEventType.TouchBegin, point);
            touch.Send(120, RawPointerEventType.TouchEnd, point);
            Assert.Equal(expected, clicks);
            scrim.ExpandTouchTarget = false;
            touch.Send(200, RawPointerEventType.TouchBegin, point);
            touch.Send(220, RawPointerEventType.TouchEnd, point);
            Assert.Equal(expected, clicks);
            touch.Send(300, RawPointerEventType.TouchBegin, new(100, 100));
            touch.Send(320, RawPointerEventType.TouchEnd, new(100, 100));
            Assert.Equal(expected + 1, clicks);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(39, 0)]
    [InlineData(40, 1)]
    [InlineData(41, 1)]
    public void OverlapUsesDistanceThenDrawingOrderAndRespectsClipping(int x, int expected)
    {
        using var clock = new MotionTestClockScope();
        var first = new Scrim { Width = 20, Height = 20 };
        var second = new Scrim { Width = 20, Height = 20 };
        Canvas.SetLeft(first, 10);
        Canvas.SetLeft(second, 50);
        var panel = new Canvas { Children = { first, second } };
        var clicked = -1;
        first.Click += (_, _) => clicked = 0;
        second.Click += (_, _) => clicked = 1;
        var window = DialogTests.Show(panel);
        using var touch = new HeadlessTouchInput(window);
        try
        {
            using var frame = window.CaptureRenderedFrame();
            var point = new Point(x, 10);
            touch.Send(100, RawPointerEventType.TouchBegin, point);
            touch.Send(120, RawPointerEventType.TouchEnd, point);
            Assert.Equal(expected, clicked);
            clicked = -1;
            panel.Clip = new RectangleGeometry(new Rect(0, 0, 35, 30));
            using var clipped = window.CaptureRenderedFrame();
            touch.Send(200, RawPointerEventType.TouchBegin, point);
            touch.Send(220, RawPointerEventType.TouchEnd, point);
            Assert.Equal(-1, clicked);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void DirectTouchWinsAndCancelledOrDecorativeTargetsDoNotInvoke()
    {
        using var clock = new MotionTestClockScope();
        var scrim = new Scrim { Width = 20, Height = 20 };
        var sibling = new Button { Width = 20, Height = 20, Background = Brushes.Red };
        Canvas.SetLeft(scrim, 30);
        var panel = new Canvas { Children = { sibling, scrim } };
        var window = DialogTests.Show(panel);
        using var touch = new HeadlessTouchInput(window);
        var count = 0;
        var direct = 0;
        scrim.Click += (_, _) => count++;
        sibling.Click += (_, _) => direct++;
        try
        {
            using var frame = window.CaptureRenderedFrame();
            var point = new Point(18, 10);
            touch.Send(100, RawPointerEventType.TouchBegin, point);
            touch.Send(120, RawPointerEventType.TouchEnd, point);
            Assert.Equal(1, direct);
            Assert.Equal(0, count);
            panel.Children.Remove(sibling);
            using var removed = window.CaptureRenderedFrame();
            touch.Send(200, RawPointerEventType.TouchBegin, point);
            touch.Send(210, RawPointerEventType.TouchCancel, point);
            touch.Send(300, RawPointerEventType.TouchBegin, point);
            touch.Send(320, RawPointerEventType.TouchEnd, point);
            Assert.Equal(1, count);
            scrim.IsDismissEnabled = false;
            touch.Send(400, RawPointerEventType.TouchBegin, point);
            touch.Send(420, RawPointerEventType.TouchEnd, point);
            Assert.Equal(1, count);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void TwoPointersWaitForTheLastReleaseAndParentConsumptionCancels(bool consume)
    {
        using var clock = new MotionTestClockScope();
        var scrim = new Scrim();
        var panel = new Grid { Children = { scrim } };
        var clicks = 0;
        scrim.Click += (_, _) => clicks++;
        panel.PointerMoved += (_, e) => e.Handled = consume;
        var window = DialogTests.Show(panel);
        using var touch = new HeadlessTouchInput(window);
        try
        {
            using var frame = window.CaptureRenderedFrame();
            touch.Send(100, RawPointerEventType.TouchBegin, new(20, 20), 1);
            touch.Send(110, RawPointerEventType.TouchBegin, new(30, 20), 2);
            touch.Send(120, RawPointerEventType.TouchUpdate, new(40, 20), 2);
            touch.Send(130, RawPointerEventType.TouchEnd, new(20, 20), 1);
            Assert.Equal(0, clicks);
            touch.Send(140, RawPointerEventType.TouchEnd, new(40, 20), 2);
            Assert.Equal(consume ? 0 : 1, clicks);
        }
        finally { window.Close(); }
    }

    private static void Click(Window window, Point point)
    { window.MouseMove(point); window.MouseDown(point, MouseButton.Left); window.MouseUp(point, MouseButton.Left); }
}
