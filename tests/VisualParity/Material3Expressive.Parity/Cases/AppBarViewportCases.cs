using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input.Raw;
using Avalonia.Layout;
using Avalonia.Media;
using ComposeAnimation.Runtime;
using ComposeAnimation.TestSupport;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Rendering;
using Material3Expressive.Tokens;
using Sys = Material3Expressive.Tokens.MaterialTokens.Sys;

namespace Material3Expressive.Parity;

public sealed record AppBarTouchConfig(bool Linear);
public sealed record AppBarViewportConfig(string Mode, bool Nested, double Velocity);

[ParitySuite("app-bar-viewport")]
public sealed class AppBarViewportCases
{
    public static IEnumerable<CaseData<AppBarTouchConfig>> TouchConfigurations()
    {
        yield return new("touch.linear", "Release partially hidden bars with 160 ms linear snaps", new(true));
        yield return new("touch.default", "Release partially hidden bars with theme snaps", new(false));
    }

    [ParityScenario("touch", Data = nameof(TouchConfigurations))]
    public async Task CaptureTouch(CaptureWriter writer)
    {
        var config = writer.Metadata.ReadConfig<AppBarTouchConfig>();
        await using var host = new AvaloniaHost(writer, 320, 360, new ManualTimeProvider());
        CaseDefaults.SetThemeColors(host, false);
        var top = new TopAppBarScrollBehavior(TopAppBarScrollMode.EnterAlways);
        var bottom = new BottomAppBarScrollBehavior
        {
            State = new(initialHeightOffset: -12 * AvaloniaHost.RenderScale)
        };
        if (config.Linear)
            top.SnapAnimationSpec = bottom.SnapAnimationSpec = new TweenSpec<float>(TimeSpan.FromMilliseconds(160),
                easing: new Avalonia.Animation.Easings.LinearEasing());
        var screen = new Scaffold
        {
            TopBar = new TopAppBar { Title = new Border(), ScrollBehavior = top,
                Background = Brushes.Blue, ScrolledContainerColor = Colors.Blue },
            BottomBar = new BottomAppBar { CustomContent = new Border(), ScrollBehavior = bottom, Background = Brushes.Black }
        };
        var viewer = new ScrollViewer { Content = new Border { Height = 800, Background = Brushes.Cyan },
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden };
        var body = new Border { Child = viewer };
        body.Bind(Border.WidthProperty, new Binding("Bounds.Width") { Source = screen });
        body.Bind(Border.HeightProperty, new Binding("Bounds.Height") { Source = screen });
        body.Bind(Border.PaddingProperty, screen.GetObservable(Scaffold.ContentPaddingProperty));
        body.Bind(MaterialWindowInsets.ConsumePaddingProperty, screen.GetObservable(Scaffold.ContentPaddingProperty));
        screen.Content = body;
        host.Mount(screen); host.Frame(-1000); host.Frame(0);

        // The bottom starts 12 DIP collapsed. A pause after dragging only the
        // top by 20 DIP leaves both bars needing a snap with zero body velocity.
        for (var frame = 1; frame <= 60; frame++)
        {
            var time = frame * 16000L;
            host.AdvanceTo(time);
            if (frame is 1 or 2 or 6)
            {
                var type = frame == 1 ? RawPointerEventType.TouchBegin :
                    frame == 2 ? RawPointerEventType.TouchUpdate : RawPointerEventType.TouchEnd;
                var point = new Point(160, frame == 1 ? 200 : 162);
                host.SendTouch(type, point);
                writer.Record(time, "input", $"{type} {point}");
                host.Draw();
            }
            host.Frame(time);
            if (frame is 1 or 2 or 6 or 7 or 8 or 11 or 15 or 16 or 17 or 18 or 22 or 27 or 32 or 40 or 60)
            {
                var id = $"frame-{frame}";
                writer.Submit(host.Snapshot(id, id, [new("viewport", "viewport", null, [
                    Measurement.Numeric("top", top.State.HeightOffset, "px"),
                    Measurement.Numeric("bottom", bottom.State.HeightOffset, "px"),
                    Measurement.Numeric("body", viewer.Offset.Y, "dip")])]));
            }
        }
    }

    public static IEnumerable<CaseData<AppBarViewportConfig>> Configurations()
    {
        foreach (var mode in new[] { "pinned", "enter", "exit" })
        foreach (var nested in new[] { false, true })
        foreach (var velocity in new[] { -450, 0, 350 })
        {
            var id = $"{mode}.{(nested ? "nested" : "combined")}.{velocity}";
            yield return new(id, "Custom viewport shared by top and bottom app bars", new(mode, nested, velocity));
        }
    }

    [ParityScenario("scroll", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<AppBarViewportConfig>();
        await using var host = new AvaloniaHost(writer, 320, 300, new ManualTimeProvider());
        CaseDefaults.SetThemeColors(host, false);
        CaseDefaults.SetColorRoles(host, false, Sys.Color.SurfaceContainer);
        var top = new TopAppBarScrollBehavior(c.Mode switch
        {
            "pinned" => TopAppBarScrollMode.Pinned, "enter" => TopAppBarScrollMode.EnterAlways,
            _ => TopAppBarScrollMode.ExitUntilCollapsed
        }) { IsScrollingContentAtStart = c.Mode == "enter" ? false : null };
        var bottom = new BottomAppBarScrollBehavior();
        var topBar = new TopAppBar { Title = new Border(), ScrollBehavior = top };
        var bottomBar = new BottomAppBar { ScrollBehavior = bottom, CustomContent = new Border() };
        var marker = new Border { Height = 6, Background = Brushes.Navy, VerticalAlignment = VerticalAlignment.Top, RenderTransform = new TranslateTransform(0, 80) };
        var body = new Grid { Background = Brushes.White, ClipToBounds = true, Children = { marker } };
        var root = new DockPanel { Background = Brushes.White, Children = { topBar, bottomBar, body } };
        DockPanel.SetDock(topBar, Dock.Top);
        DockPanel.SetDock(bottomBar, Dock.Bottom);
        var inner = new AppBarScrollScope { Child = root, BottomScrollBehavior = bottom };
        if (c.Nested) host.Mount(new AppBarScrollScope { TopScrollBehavior = top, Child = inner });
        else { inner.TopScrollBehavior = top; host.Mount(inner); }
        host.Frame(0);
        var offset = 0d;
        Vector used = default, velocity = default;
        void Scroll(double y)
        {
            var scale = AvaloniaHost.RenderScale;
            used = inner.DispatchScroll(new Vector(8, y * scale), remaining =>
            {
                var target = Math.Clamp(offset - remaining.Y / scale, 0, 72);
                var consumed = offset - target;
                offset = target;
                marker.RenderTransform = new TranslateTransform(0, 80 - offset);
                return new Vector(remaining.X * .5, consumed * scale);
            });
        }
        void Sample(string id) => writer.Submit(host.Snapshot(id, id, [new("viewport", "viewport", null, [
            Measurement.Numeric("top", top.State.HeightOffset, "px"), Measurement.Numeric("top-content", top.State.ContentOffset, "px"),
            Measurement.Numeric("bottom", bottom.State.HeightOffset, "px"), Measurement.Numeric("bottom-content", bottom.State.ContentOffset, "px"),
            Measurement.Numeric("body", offset, "dip"), Measurement.Numeric("used-x", used.X, "px"),
            Measurement.Numeric("used-y", used.Y, "px"), Measurement.Numeric("fling-y", velocity.Y, "px/s")])]));
        Sample("initial");
        async Task Release() => velocity = await inner.DispatchFlingAsync(new Vector(0, c.Velocity * AvaloniaHost.RenderScale),
            (_, _) => Task.FromResult(default(Vector)));
        for (var i = 1; i <= 90; i++)
        {
            var time = i * 16000;
            host.AdvanceTo(time);
            if (i is >= 1 and <= 4) Scroll(i switch { 1 => -24, 2 => -96, 3 => -31, _ => 18 });
            if (i == 5) _ = Release();
            host.Frame(time);
            if (i is 1 or 2 or 3 or 4 or 5 or 6 or 8 or 12 or 20 or 40 or 90) Sample($"frame-{i}");
        }
    }
}
