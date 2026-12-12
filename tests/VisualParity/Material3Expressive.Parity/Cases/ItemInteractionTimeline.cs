using Avalonia;
using Avalonia.Controls;
using Material3Expressive.Foundation.Interaction;

namespace Material3Expressive.Parity;

// Menu items, combo box options and selection controls share this event and frame order.
// The scene owns its source binding, press coordinates and measurements.
internal static class ItemInteractionTimeline
{
    internal static IEnumerable<string> Actions(bool includeNativeClick)
    {
        yield return "press";
        yield return "overlap";
        yield return "replace";
        yield return "disable";
        yield return "hover-drag";
        yield return "reattach";
        if (includeNativeClick) yield return "null-native";
    }

    internal static void Run(CaptureWriter writer, AvaloniaHost host, string action,
        Border root, Control control, Point origin, MaterialInteractionSource source,
        Action<MaterialInteractionSource?> setSource, Action<string> sample)
    {
        var content = root.Child;
        void Times(params long[] times)
        {
            foreach (var time in times)
            {
                host.AdvanceWithFrames(time);
                host.Draw();
                sample($"time-{time}");
            }
        }

        void Mutate(long time, string id, Action change, bool sampleNow = true)
        {
            host.AdvanceWithFrames(time);
            change();
            writer.Record(time, "mutation", id);
            host.Draw();
            host.Frame(time);
            if (sampleNow) sample(id);
        }

        var press = new MaterialInteractionEvent.Press(origin);
        var second = new MaterialInteractionEvent.Press(origin);
        var hover = new MaterialInteractionEvent.HoverEnter();
        var drag = new MaterialInteractionEvent.DragStart();
        sample("initial");
        if (action == "hover-drag")
        {
            Mutate(1000, "hover", () => source.Emit(hover)); Times(16000, 64000);
            Mutate(65000, "drag", () => source.Emit(drag)); Times(80000, 160000);
            Mutate(161000, "drag-stop", () => source.Emit(new MaterialInteractionEvent.DragStop(drag))); Times(176000, 240000);
            Mutate(241000, "hover-exit", () => source.Emit(new MaterialInteractionEvent.HoverExit(hover))); Times(256000, 400000);
            return;
        }
        if (action == "null-native")
        {
            Mutate(1000, "local-source", () => setSource(null));
            var center = control.TranslatePoint(new Rect(control.Bounds.Size).Center, host.Window)!.Value;
            Mutate(17000, "native-down", () => { host.Input("move", center); host.Input("down", center); }); Times(32000, 64000);
            Mutate(65000, "native-up", () => host.Input("up", center)); Times(80000, 240000, 800000);
            return;
        }
        Mutate(1000, "press", () => source.Emit(press)); Times(16000, 64000);
        switch (action)
        {
            case "overlap":
                Mutate(65000, "second-press", () => source.Emit(second));
                Mutate(66000, "first-release", () => source.Emit(new MaterialInteractionEvent.Release(press))); Times(80000, 160000, 240000);
                Mutate(241000, "second-cancel", () => source.Emit(new MaterialInteractionEvent.CancelPress(second))); break;
            case "replace":
                var old = source; source = new(); source.Emit(second);
                Mutate(65000, "replace", () => setSource(source));
                Mutate(66000, "old-release", () => old.Emit(new MaterialInteractionEvent.Release(press))); Times(80000, 160000);
                Mutate(161000, "new-press", () => source.Emit(press)); Times(176000, 240000);
                Mutate(241000, "new-release", () => source.Emit(new MaterialInteractionEvent.Release(press))); break;
            case "disable":
                Mutate(65000, "disable", () => control.IsEnabled = false); Times(80000, 160000);
                Mutate(161000, "external-release", () => source.Emit(new MaterialInteractionEvent.Release(press)));
                Mutate(177000, "disabled-press", () => source.Emit(second)); Times(192000, 240000);
                Mutate(241000, "enable", () => control.IsEnabled = true);
                Mutate(242000, "release", () => source.Emit(new MaterialInteractionEvent.Release(second))); break;
            case "reattach":
                Mutate(65000, "detach", () => root.Child = null, sampleNow: false);
                Mutate(66000, "unmounted-press", () => source.Emit(second), sampleNow: false);
                Mutate(81000, "reattach", () => root.Child = content); Times(96000, 160000);
                Mutate(161000, "old-release", () => source.Emit(new MaterialInteractionEvent.Release(second)));
                Mutate(177000, "new-press", () => source.Emit(press)); Times(192000, 240000);
                Mutate(241000, "release", () => source.Emit(new MaterialInteractionEvent.Release(press))); break;
            default:
                Times(160000, 240000);
                Mutate(241000, "release", () => source.Emit(new MaterialInteractionEvent.Release(press))); break;
        }
        Times(256000, 320000, 400000, 800000);
    }
}
