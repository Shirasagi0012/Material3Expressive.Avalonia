using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Material3Expressive.Components;
using Role = Material3Expressive.Components.ThreePaneScaffoldRole;

namespace Material3Expressive.Parity;
public sealed record PaneKeyConfig(bool Rtl, bool Anchored);

[ParitySuite("pane-expansion-key")]
public sealed class PaneExpansionKeyCases
{
    public static IEnumerable<CaseData<PaneKeyConfig>> Configurations()
    {
        foreach (var rtl in new[] { false, true })
        foreach (var anchored in new[] { false, true })
            yield return new($"{(anchored ? "anchor" : "width")}.{(rtl ? "rtl" : "ltr")}", "Remember independent splits by pane role pair",new(rtl,anchored));
    }

    [ParityScenario("switch", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<PaneKeyConfig>();
        await using var host = new AvaloniaHost(writer, 320, 140);
        var anchor = new PaneExpansionAnchor.Proportion(.65f);
        var state = new PaneExpansionState([anchor], c.Anchored ? 0 : -1);
        var divider = new Border { Width = 4, Height = 32, Background = Brushes.Black };
        var directive = PaneScaffoldDirective.Default with { MaxHorizontalPartitions = 2, HorizontalPartitionSpacerSize = 12 };
        PaneExpansionStateKey Key(Role first, Role second) => ThreePaneScaffoldValue.Calculate(directive,
            ThreePaneAdaptStrategies.ListDetail, (Role[])[first, second]).PaneExpansionStateKey;
        var a = Key(Role.Primary, Role.Secondary);
        var b = Key(Role.Primary, Role.Tertiary);
        state.SelectKey(a);
        var layout = new ListDetailPaneScaffold { ListPane = new Border { Background = Brushes.Red }, DetailPane = new Border { Background = Brushes.Blue },
            Directive = directive, PaneExpansionState = state, PaneExpansionDragHandle = divider };
        host.Mount(new Border { Background = Brushes.White, Child = layout, FlowDirection = c.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight });
        for (var frame = 0; frame <= 18; frame++)
        {
            var time = frame * 16000;
            host.AdvanceTo(time);
            switch (frame)
            {
                case 2: state.SetFirstPaneWidth(328); break;
                case 4: state.SelectKey(b); break;
                case 6: state.SetFirstPaneProportion(.73f); break;
                case 8: state.SelectKey(a); break;
                case 10: state.SelectKey(PaneExpansionStateKey.Default); break;
                case 12: state.SetFirstPaneProportion(.2f); break;
                case 14: state.SelectKey(b); break;
                case 16: state.SelectKey(a); break;
            }
            host.Frame(time);
            var fields = AvaloniaMeasurements.Geometry(divider, host.Window).Where(m => m.Name is "box" or "size").ToList();
            fields.Add(Measurement.Flag("initialAnchor", state.CurrentAnchor == anchor));
            writer.Submit(host.Snapshot($"frame-{frame}", $"frame-{frame}", [new("split","divider",null,fields.ToArray())]));
        }
    }
}
