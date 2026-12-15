using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Interaction;

namespace Material3Expressive.Parity;

public sealed record PaneGestureConfig(string Mode, bool Rtl);
[ParitySuite("pane-expansion-gesture")]
public sealed class PaneExpansionGestureCases
{
    public static IEnumerable<CaseData<PaneGestureConfig>> Configurations()
    {
        foreach (var mode in new[] { "free", "anchors", "fast", "edge", "consume", "action", "describe" })
        foreach (var rtl in new[] { false, true })
            yield return new($"{mode}.{(rtl ? "rtl" : "ltr")}", "Pointer drag, edge target and release velocity", new(mode, rtl));
    }

    [ParityScenario("drag", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var config = writer.Metadata.ReadConfig<PaneGestureConfig>();
        await using var host = new AvaloniaHost(writer, 320, 140);
        PaneExpansionAnchor[] anchors = [new PaneExpansionAnchor.Proportion(.5f), PaneExpansionAnchor.FromEnd(40), PaneExpansionAnchor.FromStart(40)];
        var anchored = config.Mode is "anchors" or "fast";
        var deltaCount = 0;
        var lastDelta = 0f;
        var state = new PaneExpansionState(anchored ? anchors : [], anchored ? 0 : -1,
            consumeDragDelta: delta =>
            {
                deltaCount++;
                lastDelta = delta;
                return config.Mode == "consume" ? delta * .5f : delta;
            });
        if (!anchored) state.SetFirstPaneProportion(.5f);
        var handle = new PaneExpansionDragHandle { Child = new Border { Width = 4, Height = 36, Background = Brushes.Black } };
        var custom = config.Mode is "action" or "describe";
        var clicks = 0;
        if (custom) handle.Semantics = new("Resize", ActionLabel: "Change split",
            OnClick: config.Mode == "action" ? () => { clicks++; return true; } : null);
        var events = new List<MaterialInteractionEvent>();
        handle.InteractionSource.Interaction += events.Add;
        var layout = new ListDetailPaneScaffold { ListPane = new Border { Background = Brushes.Red }, DetailPane = new Border { Background = Brushes.Blue },
            PaneExpansionState = state, PaneExpansionDragHandle = handle,
            Directive = PaneScaffoldDirective.Default with { MaxHorizontalPartitions = 2, HorizontalPartitionSpacerSize = 12 } };
        host.Mount(new Border { FlowDirection = config.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, Child = layout, Background = Brushes.White });
        for (var frame = 0; frame <= 42; frame++)
        {
            var time = frame * 16000;
            host.AdvanceTo(time);
            var sign = config.Rtl ? -1 : 1;
            var end = config.Mode is "edge" or "fast" ? 159 : 62;
            if (custom && frame is 1 or 2)
            {
                if (frame == 1) { host.Input("move", new Point(160,70)); host.Input("down", new Point(160,70)); }
                else host.Input("up", new Point(160,70));
            }
            switch (frame - (custom ? 3 : 0))
            {
                case 1: host.Input("move", new Point(160,70)); host.Input("down", new Point(160,70)); break;
                case 2: host.Input("move", new Point(160 + 15 * sign,70)); break;
                case 3: host.Input("move", new Point(160 + 37 * sign,70)); break;
                case 4: host.Input("move", new Point(160 + end * sign,70)); break;
                case 5: host.Input("up", new Point(160 + end * sign,70)); break;
            }
            host.Frame(time);
            if (frame > 8 && frame is not (16 or 24 or 42)) continue;
            var fields = AvaloniaMeasurements.Geometry(handle, host.Window).Where(m => m.Name is "box" or "size").ToList();
            fields.Add(Measurement.Numeric("starts", events.OfType<MaterialInteractionEvent.DragStart>().Count(), "count"));
            fields.Add(Measurement.Numeric("stops", events.OfType<MaterialInteractionEvent.DragStop>().Count(), "count"));
            fields.Add(Measurement.Numeric("anchor", Array.IndexOf(anchors, state.CurrentAnchor), "index"));
            fields.Add(Measurement.Numeric("deltaCount", deltaCount, "count"));
            fields.Add(Measurement.Numeric("lastDelta", lastDelta, "px"));
            if (custom)
            {
                fields.Add(Measurement.Numeric("clicks", clicks, "count"));
                fields.Add(Measurement.Numeric("presses", events.OfType<MaterialInteractionEvent.Press>().Count(), "count"));
                fields.Add(Measurement.Numeric("releases", events.OfType<MaterialInteractionEvent.Release>().Count(), "count"));
                fields.Add(Measurement.Numeric("cancelled", events.OfType<MaterialInteractionEvent.CancelPress>().Count(), "count"));
            }
            writer.Submit(host.Snapshot($"frame-{frame}", $"frame-{frame}", [new("divider","handle",null,fields.ToArray())]));
        }
    }
}
