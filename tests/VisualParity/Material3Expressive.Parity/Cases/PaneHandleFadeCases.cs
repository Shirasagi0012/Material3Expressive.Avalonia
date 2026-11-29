using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Material3Expressive.Components;

namespace Material3Expressive.Parity;

public sealed record PaneHandleFadeConfig(bool Rtl);

[ParitySuite("pane-handle-fade")]
public sealed class PaneHandleFadeCases
{
    public static IEnumerable<CaseData<PaneHandleFadeConfig>> Configurations() =>
        [new("ltr", "Forward and reversed divider placement", new(false)),
         new("rtl", "Mirrored forward and reversed divider placement", new(true))];

    [ParityScenario("seek", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var config = writer.Metadata.ReadConfig<PaneHandleFadeConfig>();
        await using var host = new AvaloniaHost(writer, 320, 140);
        var expanded = PaneAdaptedValue.Expanded;
        var hidden = PaneAdaptedValue.Hidden;
        var initial = new ThreePaneScaffoldValue(expanded, expanded, hidden);
        var next = new ThreePaneScaffoldValue(expanded, hidden, expanded);
        var state = new MutableThreePaneScaffoldState(initial);
        var marker = new Border { Width = 6, Height = 32, Background = Brushes.Black };
        var layout = new ListDetailPaneScaffold
        {
            Directive = PaneScaffoldDirective.Default with { MaxHorizontalPartitions = 2, HorizontalPartitionSpacerSize = 12,
                DefaultPanePreferredWidth = 68 },
            ScaffoldState = state,
            ListPane = new Border(), DetailPane = new Border(), ExtraPane = new Border(),
            PaneExpansionDragHandle = new PaneExpansionDragHandle { Child = marker }
        };
        host.Mount(new Border { Child = layout, Background = Brushes.White,
            FlowDirection = config.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight });
        for (var frame = 0; frame <= 16; frame++)
        {
            var time = frame * 16000;
            host.AdvanceTo(time);
            switch (frame)
            {
                case 2: await state.SeekToAsync(.15f, next); break;
                case 4: await state.SeekToAsync(.35f); break;
                case 6: await state.SeekToAsync(.6f); break;
                case 8: await state.SeekToAsync(.2f); break;
                case 10: await state.SnapToAsync(next); break;
                case 12: await state.SeekToAsync(.25f, initial); break;
                case 14: await state.SnapToAsync(initial); break;
            }
            host.Frame(time);
            var fields = AvaloniaMeasurements.Geometry(marker, host.Window).Where(m => m.Name == "box").ToArray();
            writer.Submit(host.Snapshot($"frame-{frame}", $"frame-{frame}", [new("handle", "marker", null, fields)]));
        }
    }
}
