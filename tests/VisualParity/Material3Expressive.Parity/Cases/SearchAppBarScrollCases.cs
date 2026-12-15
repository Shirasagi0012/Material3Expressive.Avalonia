using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input.Raw;
using Avalonia.Media;
using Avalonia.VisualTree;
using ComposeAnimation.Runtime;
using ComposeAnimation.TestSupport;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Rendering;

namespace Material3Expressive.Parity;

public sealed record SearchAppBarScrollConfig(string Action, bool Rtl = false, bool Reverse = false, bool Stretch = false);

[ParitySuite("search-app-bar-scroll")]
public sealed class SearchAppBarScrollCases
{
    public static IEnumerable<CaseData<SearchAppBarScrollConfig>> Configurations()
    {
        yield return new("touch.tween", "Release after a pause with a 160 ms linear snap", new("touch-tween", Stretch: true));
        yield return new("touch.snap", "Pause after a 38 DIP touch drag and release between endpoints", new("touch-snap", Stretch: true));
        yield return new("touch.fling", "Drag the main viewport through the search bar limit and coast", new("fling", Stretch: true));
        yield return new("touch.reverse", "Fling the main viewport with a reverse search policy", new("fling", Reverse: true, Stretch: true));
        // Keep explicit-width inputs as a regression for minimum constraints on caller
        // controls. Stretch inputs isolate the scroll integration without fixing its size.
        foreach (var stretch in new[] { false, true })
        {
            var suffix = stretch ? ".stretch" : "";
            foreach (var rtl in new[] { false, true })
            foreach (var action in new[] { "scroll", "snap", "disable", "replace" })
                yield return new($"{action}.{(rtl ? "rtl" : "ltr")}{suffix}", "Search app bar with a real Scaffold main scroll viewport", new(action, rtl, Stretch: stretch));
            foreach (var rtl in new[] { false, true })
                yield return new($"scroll.reverse.{(rtl ? "rtl" : "ltr")}{suffix}", "Reverse search policy pre/post consumption", new("scroll", rtl, true, stretch));
        }
    }

    [ParityScenario("scroll", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<SearchAppBarScrollConfig>();
        var touch = c.Action is "fling" or "touch-snap" or "touch-tween";
        await using var host = new AvaloniaHost(writer, 400, 300, touch ? new ManualTimeProvider() : null);
        CaseDefaults.SetThemeColors(host, false);
        var behavior = c.Action == "touch-tween"
            ? new SearchBarScrollBehavior(new(), new TweenSpec<float>(TimeSpan.FromMilliseconds(160),
                easing: new Avalonia.Animation.Easings.LinearEasing()))
            : new SearchBarScrollBehavior { ReverseLayout = c.Reverse };
        Border input = c.Stretch ? new FillWidthMarker() : new Border();
        input.Height = 56; input.Background = Brushes.Magenta;
        if (!c.Stretch) input.Width = 240;
        var bar = new AppBarWithSearch { InputField = input, ScrollBehavior = behavior };
        var rows = new StackPanel();
        foreach (var i in Enumerable.Range(0, 20))
            rows.Children.Add(new Border { Height = 40, Background = i % 2 == 0 ? Brushes.Cyan : Brushes.Yellow });
        var viewer = new ScrollViewer { Content = rows, IsScrollInertiaEnabled = touch,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden };
        var screen = new Scaffold { TopBar = bar, FlowDirection = c.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
        var body = new Border { Child = viewer };
        body.Bind(Border.WidthProperty, new Binding("Bounds.Width") { Source = screen });
        body.Bind(Border.HeightProperty, new Binding("Bounds.Height") { Source = screen });
        body.Bind(Border.PaddingProperty, screen.GetObservable(Scaffold.ContentPaddingProperty));
        body.Bind(MaterialWindowInsets.ConsumePaddingProperty, screen.GetObservable(Scaffold.ContentPaddingProperty));
        screen.Content = body;
        host.Mount(screen); host.Frame(-1000); host.Frame(0);
        AppBarSmoothScrollConnection Connection()
        {
            var scope = screen.GetVisualDescendants().OfType<AppBarScrollScope>().Single();
            return scope.Connection
                ?? throw new InvalidOperationException("The search main viewport did not connect.");
        }
        void Sample(string id) => writer.Submit(host.Snapshot(id, id, [
            new ProbePoint("bar", "search-app-bar", null, AvaloniaMeasurements.Geometry(bar, host.Window).ToArray()),
            new ProbePoint("viewport", "scroll-viewport", null, AvaloniaMeasurements.Geometry(viewer, host.Window).ToArray()),
            new ProbePoint("scroll", "scroll-state", null,
            [Measurement.Numeric("offset", behavior.State.ScrollOffset, "dip"), Measurement.Numeric("limit", behavior.State.ScrollOffsetLimit, "dip"),
                Measurement.Numeric("content", behavior.State.ContentOffset, "dip"), Measurement.Numeric("body", viewer.Offset.Y, "dip")]) ]));
        void Change(long time, string id, Action change) { host.AdvanceWithFrames(time); change(); writer.Record(time, "scroll", id); host.Draw(); Sample(id); }
        void At(params long[] times) { foreach (var time in times) { host.AdvanceWithFrames(time); host.Draw(); Sample($"time-{time}"); } }
        void Delta(double value) => Connection().Tracker!.ApplyVerticalScrollDelta(value);
        Sample("initial");
        if (touch)
        {
            _ = Connection();
            var snap = c.Action != "fling";
            for (var frame = 1; frame <= 64; frame++)
            {
                var time = frame * 16000L;
                host.AdvanceTo(time);
                if (frame is 1 or 2 or 10 || !snap && frame is 3 or 4 or 6 or 8)
                {
                    var type = frame == 1 ? RawPointerEventType.TouchBegin :
                        frame == 10 ? RawPointerEventType.TouchEnd : RawPointerEventType.TouchUpdate;
                    // Hold for 128 ms after a single move, or coast from 1500 DIP/s.
                    var distance = snap ? (frame == 1 ? 0 : 38) : (Math.Min(frame, 8) - 1) * 24;
                    var point = new Point(200, 250 - distance);
                    host.SendTouch(type, point);
                    writer.Record(time, "input", $"{type} {point}");
                    host.Draw();
                }
                host.Frame(time);
                if (frame <= 16 || frame % 4 == 0) Sample($"time-{time}");
            }
            return;
        }
        Change(1000, "up-20", () => Delta(20)); At(16000);
        if (c.Action == "snap")
        {
            // The caller's explicit post-fling uses the component's frame clock while the
            // connected participant mirrors live state and updates the real viewport.
            Change(17000, "settle", () => _ = behavior.OnPostFlingAsync(0));
            At(32000, 48000, 64000, 96000, 160000, 320000, 640000); return;
        }
        if (c.Action == "disable") Change(17000, "disable", () => behavior.CanScroll = false);
        if (c.Action == "replace") Change(17000, "replace", () => bar.ScrollBehavior = behavior = new SearchBarScrollBehavior());
        Change(33000, "cross-limit", () => Delta(100)); At(48000);
        Change(65000, "body-scroll", () => Delta(40)); At(80000);
        Change(97000, "down-12", () => Delta(-12)); At(112000);
        Change(129000, "down-to-start", () => Delta(-180)); At(144000, 320000);
    }

    // Compose fillMaxWidth consumes the maximum during measure. Avalonia's Stretch
    // alignment alone only stretches within the width its parent finally allocates.
    private sealed class FillWidthMarker : Border
    {
        protected override Size MeasureOverride(Size availableSize) => new(availableSize.Width, 56);
    }
}
