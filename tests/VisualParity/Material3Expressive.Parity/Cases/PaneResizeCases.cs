using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Rendering;
using Role = Material3Expressive.Components.ThreePaneScaffoldRole;

namespace Material3Expressive.Parity;
public sealed record PaneResizeConfig(string Edge, bool Rtl, bool Handle, bool Rounded = false);

[ParitySuite("pane-resize")]
public sealed class PaneResizeCases
{
    public static IEnumerable<CaseData<PaneResizeConfig>> Configurations()
    {
        foreach (var edge in Enum.GetValues<DockedEdge>())
        foreach (var rtl in edge is DockedEdge.Start or DockedEdge.End ? new[] { false, true } : new[] { false })
        {
            var handle = edge == DockedEdge.End;
            yield return new($"{edge.ToString().ToLowerInvariant()}.{(rtl ? "rtl" : "ltr")}", "Cycle, drag and restore the last measured pane size", new(edge.ToString(), rtl, handle));
            // The handle and body fill opposite corners of the same clipped pane.
            if (handle)
                yield return new($"end.{(rtl ? "rtl" : "ltr")}.rounded", "Resize a pane with asymmetric rounded corners and a shadow", new(edge.ToString(), rtl, handle, true));
        }
    }

    [ParityScenario("resize", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<PaneResizeConfig>();
        await using var host = new AvaloniaHost(writer, 240, 180);
        var edge = Enum.Parse<DockedEdge>(c.Edge);
        var state = new DragToResizeState(edge, 54, 150);
        var body = new Border { Background = Brushes.Blue };
        var pane = new AnimatedPane { Child = body };
        if (c.Rounded)
            pane.Shape = new RoundedCornerShape
            {
                TopStart = new(24, RelativeUnit.Absolute), TopEnd = new(8, RelativeUnit.Absolute),
                BottomEnd = new(20, RelativeUnit.Absolute), BottomStart = new(4, RelativeUnit.Absolute)
            };
        if (c.Handle) pane.DragToResizeHandle = new Border { Height = 20, Background = Brushes.Green };
        var directive = PaneScaffoldDirective.Default with { DefaultPanePreferredWidth = 100, DefaultPanePreferredHeight = 100 };
        var strategies = ThreePaneAdaptStrategies.ListDetail with { Primary = new PaneAdaptStrategy.Levitate(RelativePoint.Center, DragToResizeState: state) };
        var layout = new ListDetailPaneScaffold { DetailPane = pane, ListPane = new Border { Background = Brushes.White }, Directive = directive,
            Value = ThreePaneScaffoldValue.Calculate(directive, strategies, Role.Primary) };
        host.Mount(new Border { Child = layout, FlowDirection = c.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight });
        var horizontal = edge is DockedEdge.Start or DockedEdge.End;
        for (var i = 0; i <= 138; i++)
        {
            var time = i * 16000;
            host.AdvanceTo(time);
            var p = new Point(120, c.Handle ? 50 : 90);
            var displacement = i == 4 ? 8 : i is 5 or 6 ? 21 : 0;
            p += horizontal ? new Vector(displacement,0) : new Vector(0,displacement);
            if (i is 1 or 4 or 5 or 12) host.Input("move", p);
            if (i is 2 or 13 or 43 or 76 or 111) host.Input("down", p);
            if (i is 6 or 14 or 44 or 77 or 112) host.Input("up", p);
            host.Frame(time);
            if (i is not (0 or 4 or 5 or 6 or 14 or 16 or 20 or 35 or 44 or 49 or 69 or 77 or 84 or 110 or 113 or 138)) continue;
            var values = AvaloniaMeasurements.Geometry(body, host.Window).Where(m => m.Name is "box" or "size")
                .Append(Measurement.Numeric("rawSize", state.Size, "px"))
                .Append(Measurement.Text("mode", state.CurrentMode.ToString())).ToArray();
            writer.Submit(host.Snapshot($"frame-{i}", $"frame-{i}", [new("content","pane",null,values)]));
        }
    }
}
