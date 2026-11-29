using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Interaction;

namespace Material3Expressive.Parity;

[ParitySuite("tab-row-drag-source")]
public sealed class TabRowDragSourceCases
{
    public static IEnumerable<CaseData<TabRowConfig>> Gestures()
    {
        foreach (var rtl in new[] { false, true })
        foreach (var action in new[] { "release", "cancel", "detach" })
            yield return new($"{action}.{(rtl ? "rtl" : "ltr")}", "Touch drag lifetime of the tab strip",
                new(Scrollable: true, Content: "icon", Rtl: rtl, Count: 6, Width: 240, Action: action));
    }

    [ParityScenario("gesture", Data = nameof(Gestures))]
    public async Task Gesture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<TabRowConfig>();
        await using var host = new AvaloniaHost(writer, 384, 180);
        var scene = new TabRowCases.TabScene(host, c);
        var state = new TabRowScrollState();
        TabRowAppearance.SetScrollState(scene.Row, state);
        var events = new List<MaterialInteractionEvent>();
        state.InteractionSource.Interaction += events.Add;
        host.Mount(scene.Root);
        host.Frame(0);
        using var touch = Activator.CreateInstance<TouchDevice>();
        var impl = typeof(TopLevel).GetProperty("PlatformImpl", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.GetValue(host.Window)!;
        var inputRoot = (IInputRoot)impl.GetType().GetProperty("InputRoot")!.GetValue(impl)!;
        var input = (Action<RawInputEventArgs>)impl.GetType().GetProperty("Input")!.GetValue(impl)!;
        void Sample(string id)
        {
            var starts = events.OfType<MaterialInteractionEvent.DragStart>().ToArray();
            var stops = events.OfType<MaterialInteractionEvent.DragStop>().ToArray();
            var cancels = events.OfType<MaterialInteractionEvent.DragCancel>().ToArray();
            writer.Submit(host.Snapshot(id, id, [new("scroll", "tab-strip", null, [
                Measurement.Numeric("starts", starts.Length, "count"), Measurement.Numeric("stops", stops.Length, "count"),
                Measurement.Numeric("cancels", cancels.Length, "count"), Measurement.Numeric("value", state.Value, "px"),
                Measurement.Flag("paired", stops.All(e => starts.Contains(e.Start)) && cancels.All(e => starts.Contains(e.Start)))
            ])]));
        }
        Sample("initial");
        void Touch(long time, string id, RawPointerEventType type, double distance)
        {
            host.AdvanceTo(time);
            var point = new Point(170 + (c.Rtl ? distance : -distance), 40);
            input((RawTouchEventArgs)Activator.CreateInstance(typeof(RawTouchEventArgs), touch, (ulong)(1000 + time / 1000),
                inputRoot, type, point, RawInputModifiers.None, 1L)!);
            writer.Record(time, "input", id);
            host.Frame(time); Sample(id);
        }
        Touch(16000, "down", RawPointerEventType.TouchBegin, 0);
        Touch(32000, "drag", RawPointerEventType.TouchUpdate, 40);
        Touch(48000, "moving", RawPointerEventType.TouchUpdate, 65);
        if (c.Action == "detach")
        {
            host.AdvanceTo(64000); host.Window.Content = null;
            writer.Record(64000, "mutation", "detach");
            host.Frame(64000); Sample("detach");
        }
        else Touch(320000, "end", c.Action == "cancel" ? RawPointerEventType.TouchCancel : RawPointerEventType.TouchEnd, 65);
    }
}
