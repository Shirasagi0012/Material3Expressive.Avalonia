using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using ComposeAnimation.TestSupport;
using Material3Expressive.Components;
using Material3Expressive.Tokens;
using Sys = Material3Expressive.Tokens.MaterialTokens.Sys;

namespace Material3Expressive.Parity;

public sealed record AppBarViewportConfig(string Mode, bool Nested, double Velocity);

[ParitySuite("app-bar-viewport")]
public sealed class AppBarViewportCases
{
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
