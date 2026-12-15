using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Interactivity;
using Avalonia.Media;
using Material3Expressive.Parity;
using Xunit;
using static Material3Expressive.Parity.Tests.ParityFixture;

namespace Material3Expressive.Parity.Tests;

public sealed class PointerTimeTests
{
    [AvaloniaFact]
    public async Task PointerEventsUseLogicalTimeAndPreserveCaptureWithoutSendingFrames()
    {
        var result = await Actual(async writer =>
        {
            await using var host = new AvaloniaHost(writer, 80, 80);
            var target = new Border { Width = 20, Height = 20, Background = Brushes.Red,
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top };
            var observed = new List<(string Kind, ulong Time, bool Pressed, IPointer Pointer, Point Position)>();
            void Record(string kind, PointerEventArgs e)
                => observed.Add((kind, e.Timestamp, e.GetCurrentPoint(target).Properties.IsLeftButtonPressed,
                    e.Pointer, e.GetPosition(host.Window)));
            target.AddHandler(InputElement.PointerPressedEvent, (_, e) =>
            {
                Record("down", e);
                e.Pointer.Capture(target);
            }, RoutingStrategies.Bubble, true);
            target.AddHandler(InputElement.PointerMovedEvent, (_, e) => Record("move", e), RoutingStrategies.Bubble, true);
            target.AddHandler(InputElement.PointerReleasedEvent, (_, e) => Record("up", e), RoutingStrategies.Bubble, true);
            host.Mount(new Canvas { Children = { target } }); host.Frame(0);
            host.AdvanceTo(1000); host.Input("down", new Point(10, 10));
            // Passive work must not become event time or an extra animation frame.
            host.Draw(); writer.Submit(host.Snapshot("pressed", "pressed", [])); host.Draw();
            host.AdvanceTo(17000); host.Input("move", new Point(60, 60));
            host.AdvanceTo(33000); host.Input("up", new Point(60, 60));
            Assert.Null(observed[0].Pointer.Captured);
            host.AdvanceTo(49000); host.Input("move", new Point(60, 60));
            Assert.Equal(new[] { "down", "move", "up" }, observed.Select(x => x.Kind));
            Assert.Equal(new ulong[] { 1001, 1017, 1033 }, observed.Select(x => x.Time));
            Assert.Equal(new[] { true, true, false }, observed.Select(x => x.Pressed));
            Assert.All(observed, x => Assert.Same(observed[0].Pointer, x.Pointer));
            Assert.Equal(new Point(60, 60), observed[1].Position);
            Assert.Equal(0, host.FrameTimeUs);
        });
        Assert.Empty(result.Capture.Errors);
        Assert.Single(result.Capture.Trace, e => e.Operation == "frame");
    }

    [AvaloniaFact]
    public async Task TouchAndWheelUseTheSameEventClockAndLeaveFramingToTheScene()
    {
        var result = await Actual(async writer =>
        {
            await using var host = new AvaloniaHost(writer, 80, 80);
            var target = new Border { Width = 20, Height = 20, Background = Brushes.Red };
            var observed = new List<(ulong Time, IPointer Pointer, Point Position)>();
            target.PointerPressed += (_, e) => observed.Add((e.Timestamp, e.Pointer, e.GetPosition(target)));
            target.PointerMoved += (_, e) => observed.Add((e.Timestamp, e.Pointer, e.GetPosition(target)));
            target.PointerReleased += (_, e) => observed.Add((e.Timestamp, e.Pointer, e.GetPosition(target)));
            var wheel = new List<(ulong Time, Vector Delta)>();
            target.PointerWheelChanged += (_, e) => wheel.Add((e.Timestamp, e.Delta));
            host.Mount(new Canvas { Children = { target } });
            host.Frame(0);
            host.AdvanceTo(600_123);
            host.SendTouch(RawPointerEventType.TouchBegin, new(10, 10));
            host.AdvanceTo(616_123);
            host.SendTouch(RawPointerEventType.TouchUpdate, new(40, 42));
            host.SendTouch(RawPointerEventType.TouchEnd, new(40, 42));
            host.AdvanceTo(640_000);
            host.SendWheel(new(12, 12), new(0, -0.5));
            Assert.Equal(new ulong[] { 1600, 1616, 1616 }, observed.Select(e => e.Time));
            Assert.All(observed, e => Assert.Same(observed[0].Pointer, e.Pointer));
            Assert.Equal(PointerType.Touch, observed[0].Pointer.Type);
            Assert.Equal(new Point(40, 42), observed[1].Position);
            Assert.Null(observed[0].Pointer.Captured);
            Assert.Equal((1640UL, new Vector(0, -0.5)), Assert.Single(wheel));
            Assert.Equal(0, host.FrameTimeUs);
            writer.Submit(host.Snapshot("events", "events", []));
        });
        Assert.Empty(result.Capture.Errors);
        Assert.Single(result.Capture.Trace, e => e.Operation == "frame");
    }
}
