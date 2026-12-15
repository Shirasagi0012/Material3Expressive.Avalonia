using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Rendering;
using Role = Material3Expressive.Components.ThreePaneScaffoldRole;

namespace Material3Expressive.Parity;

public sealed record PaneOutlineConfig(bool Rtl);

[ParitySuite("pane-outline")]
public sealed class PaneOutlineCases
{
    public static IEnumerable<CaseData<PaneOutlineConfig>> Configurations()
    {
        foreach (var rtl in new[] { false, true })
            yield return new($"levitated.{(rtl ? "rtl" : "ltr")}",
                "AndroidX Pane.kt shadow and clip modifiers on Core primitives, outside the Core AnimatedPane API", new(rtl));
    }

    [ParityScenario("outline", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var config = writer.Metadata.ReadConfig<PaneOutlineConfig>();
        await using var host = new AvaloniaHost(writer, 240, 180);
        var body = new Border { Background = Brushes.Blue };
        var pane = new AnimatedPane { Child = body, Shape = new RoundedCornerShape(18) };
        var cut = new CutCornerShape
        {
            TopStart = new(40, RelativeUnit.Absolute), TopEnd = new(8, RelativeUnit.Absolute),
            BottomEnd = new(16, RelativeUnit.Absolute), BottomStart = new(4, RelativeUnit.Absolute)
        };
        var directive = PaneScaffoldDirective.Default with { DefaultPanePreferredWidth = 100, DefaultPanePreferredHeight = 100 };
        var strategies = ThreePaneAdaptStrategies.ListDetail with { Primary = new PaneAdaptStrategy.Levitate(RelativePoint.Center) };
        var scaffold = new ListDetailPaneScaffold
        {
            DetailPane = pane, ListPane = new Border { Background = Brushes.White }, Directive = directive,
            Value = ThreePaneScaffoldValue.Calculate(directive, strategies, Role.Primary)
        };
        host.Mount(new Border { Child = scaffold, FlowDirection = config.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight });
        Sample("rounded", 0);
        Sample("cut", 16000, () => pane.Shape = cut);
        Sample("relative", 32000, () => cut.TopStart = new(.75, RelativeUnit.Relative));
        Sample("resized", 48000, () => scaffold.Directive = directive with
            { DefaultPanePreferredWidth = 136, DefaultPanePreferredHeight = 76 });
        Sample("rectangle", 64000, () => pane.Shape = null);

        void Sample(string id, long time, Action? mutation = null)
        {
            if (mutation is not null)
            {
                host.AdvanceTo(time);
                mutation();
                writer.Record(time, "mutation", id);
            }
            host.Frame(time);
            var geometry = AvaloniaMeasurements.Geometry(body, host.Window).Where(x => x.Name is "box" or "size");
            writer.Submit(host.Snapshot(id, id, [new("content", "pane", null, geometry.ToArray())]));
        }
    }
}
