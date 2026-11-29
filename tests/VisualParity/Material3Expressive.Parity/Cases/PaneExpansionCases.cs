using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Material3Expressive.Components;

namespace Material3Expressive.Parity;

public sealed record PaneExpansionConfig(bool Rtl, bool Anchored);

[ParitySuite("pane-expansion")]
public sealed class PaneExpansionCases
{
    public static IEnumerable<CaseData<PaneExpansionConfig>> Configurations()
    {
        foreach (var rtl in new[] { false, true })
        foreach (var anchored in new[] { false, true })
            yield return new($"{(anchored ? "anchor" : "width")}.{(rtl ? "rtl" : "ltr")}", "Change pane split and move the divider between anchors", new(rtl, anchored));
    }

    [ParityScenario("expand", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var config = writer.Metadata.ReadConfig<PaneExpansionConfig>();
        await using var host = new AvaloniaHost(writer, 321, 160);
        PaneExpansionAnchor[] anchors = [new PaneExpansionAnchor.Proportion(.31f), PaneExpansionAnchor.FromEnd(43)];
        var state = new PaneExpansionState(anchors, config.Anchored ? 0 : -1);
        var handle = new Border { Width = 5, Height = 33, Background = Brushes.Black };
        var layout = new ListDetailPaneScaffold
        {
            ListPane = new Border { Background = Brushes.Red }, DetailPane = new Border { Background = Brushes.Blue },
            PaneExpansionState = state, PaneExpansionDragHandle = handle,
            Directive = PaneScaffoldDirective.Default with { MaxHorizontalPartitions = 2, HorizontalPartitionSpacerSize = 13,
                ExcludedBounds = [new Rect(107, 0, 7, 160)] }
        };
        host.Mount(new Border { FlowDirection = config.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
            Child = layout, Background = Brushes.White });
        for (var frame = 0; frame <= 36; frame++)
        {
            var time = frame * 16000;
            host.AdvanceTo(time);
            if (config.Anchored)
            {
                if (frame == 2) _ = state.AnimateToAsync(anchors[1], 75);
            }
            else
            {
                switch (frame)
                {
                    case 1: state.SetFirstPaneWidth(327); break;
                    case 2: state.SetFirstPaneProportion(.37f); break;
                    case 3: state.SetFirstPaneWidth(0); break;
                    case 4: state.SetFirstPaneProportion(1); break;
                    case 5: state.SetFirstPaneWidth(9000); break;
                    case 6: state.Clear(); break;
                }
            }
            host.Frame(time);
            if (frame > 7 && frame is not (12 or 20 or 36)) continue;
            var fields = AvaloniaMeasurements.Geometry(handle, host.Window).Where(m => m.Name is "box" or "size").ToList();
            fields.Add(Measurement.Flag("unspecified", state.IsUnspecified));
            fields.Add(Measurement.Flag("endAnchor", state.CurrentAnchor == anchors[1]));
            writer.Submit(host.Snapshot($"frame-{frame}", $"frame-{frame}", [new("divider", "handle", null, fields.ToArray())]));
        }
    }
}
