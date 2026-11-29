using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Material3Expressive.Components;

namespace Material3Expressive.Parity;

public sealed record PaneMarginConfig(bool Rtl, bool TwoPanes);

[ParitySuite("pane-margin-rulers")]
public sealed class PaneMarginRulerCases
{
    public static IEnumerable<CaseData<PaneMarginConfig>> Configurations()
    {
        foreach (var rtl in new[] { false, true })
        foreach (var two in new[] { false, true })
            yield return new($"{(two ? "two" : "one")}.{(rtl ? "rtl" : "ltr")}",
                "Rulers from nested and moving ancestors combined with fixed margins", new(rtl, two));
    }

    [ParityScenario("placement", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<PaneMarginConfig>();
        await using var host = new AvaloniaHost(writer, 320, 160);
        var safe = new PaneMarginRuler();
        var toolbar = new PaneMarginRuler();
        var detail = new Border { Background = Brushes.Blue };
        var list = new Border { Background = Brushes.Red };
        ThreePaneScaffold.SetPaneMargins(detail, new Thickness(7.25, 5, 12, 9));
        ThreePaneScaffold.SetPaneMarginRulers(detail, safe, toolbar);
        ThreePaneScaffold.SetPaneMarginRulers(list, safe);
        var layout = new ListDetailPaneScaffold
        {
            DetailPane = detail, ListPane = list,
            Directive = PaneScaffoldDirective.Default with { MaxHorizontalPartitions = c.TwoPanes ? 2 : 1,
                DefaultPanePreferredWidth = 105, HorizontalPartitionSpacerSize = 14 }
        };
        var inner = new Border { Child = layout, Padding = new Thickness(8, 6, 7, 4) };
        var outer = new Border { Child = inner, Padding = new Thickness(13, 7, 9, 11), Background = Brushes.White,
            FlowDirection = c.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
        safe.SetInsets(outer, new Thickness(36.375, 21.125, 32, 18.5));
        for (var step = 0; step <= 6; step++)
        {
            switch (step)
            {
                case 0: host.Mount(outer); break;
                case 1: toolbar.SetInsets(inner, new Thickness(3, 40, 10, 1)); break;
                case 2: safe.SetInsets(inner, new Thickness(double.NaN, 10, 55, double.NaN)); break;
                case 3: outer.Padding = new Thickness(28, 12, 4, 2); break;
                case 4: safe.ClearInsets(inner); break;
                case 5: safe.ClearInsets(outer); break;
                case 6: ThreePaneScaffold.SetPaneMarginRulers(detail); break;
            }
            host.Frame(step * 16000);
            var panes = c.TwoPanes ? new[] { detail, list } : [detail];
            var points = panes.Select((pane, index) => new ProbePoint(index == 0 ? "detail" : "list", "pane", null,
                AvaloniaMeasurements.Geometry(pane, host.Window).Where(m => m.Name == "box").ToArray())).ToArray();
            writer.Submit(host.Snapshot($"step-{step}", $"step-{step}", points));
        }
    }
}
