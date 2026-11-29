using Avalonia.Controls;
using ComposeAnimation;
using Material3Expressive.Components;

namespace Material3Expressive.Parity;

[ParitySuite("tab-row-scroll-state")]
public sealed class TabRowScrollStateCases
{
    public static IEnumerable<CaseData<TabRowConfig>> Configurations()
    {
        foreach (var action in new[] { "jump", "animate", "replace" })
        foreach (var native in new[] { false, true })
        foreach (var rtl in new[] { false, true })
            yield return new($"{action}.{(native ? "native" : "standalone")}.{(rtl ? "rtl" : "ltr")}",
                "Hoisted tab strip position independent of selection",
                new(Variant: native ? "secondary" : "primary", Scrollable: true, Content: "icon",
                    Native: native, Rtl: rtl, Count: 6, Width: 240, Action: action));
    }

    [ParityScenario("scroll", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var config = writer.Metadata.ReadConfig<TabRowConfig>();
        await using var host = new AvaloniaHost(writer, 384, 180);
        var scene = new TabRowCases.TabScene(host, config);
        var state = new TabRowScrollState();
        TabRowAppearance.SetScrollState(scene.Row, state);
        host.Mount(scene.Root);
        host.Frame(-1000);
        host.Frame(0);
        long next = 16000;
        void At(long time, string id, Action? action = null)
        {
            while (next <= time) { host.Frame(next); next += 16000; }
            host.AdvanceTo(time);
            if (action is not null)
            {
                action();
                writer.Record(time, "mutation", id);
                host.Draw();
            }
            var selected = scene.Row is TabRow row ? row.SelectedIndex : ((TabControl)scene.Row).SelectedIndex;
            writer.Submit(host.Snapshot(id, id, [
                new("scroll", "scroll", null, [
                    Measurement.Numeric("value", state.Value, "px"), Measurement.Numeric("maximum", state.MaxValue, "px"),
                    Measurement.Numeric("viewport", state.ViewportSize, "px"), Measurement.Numeric("selected", selected, "index")]),
                new("tab", "tab", null, AvaloniaMeasurements.Geometry(scene.Items[2], host.Window)
                    .Where(m => m.Name is "box" or "size").ToArray())]));
        }
        At(0, "initial");
        if (config.Action == "jump")
        {
            At(1000, "jump", () => state.ScrollTo(301));
            At(17000, "past-end", () => state.ScrollTo(4500));
            At(33000, "grow", () => scene.Row.Width = 300);
            At(48000, "after-grow-frame");
            At(49000, "past-start", () => state.ScrollTo(-400));
        }
        else
        {
            At(1000, "start", () => _ = state.AnimateScrollToAsync(680, AnimationScope.Get(scene.Row)));
            At(32000, "moving");
            At(64000, "before-interrupt");
            if (config.Action == "replace")
                At(65000, "replace", () => TabRowAppearance.SetScrollState(scene.Row, state = new(180)));
            else
                At(65000, "jump", () => state.ScrollTo(193));
            At(96000, "after-interrupt");
            At(800000, "late");
        }
    }
}
